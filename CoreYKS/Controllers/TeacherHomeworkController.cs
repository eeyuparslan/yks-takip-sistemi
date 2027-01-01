using System.Globalization;
using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Teacher)]
public class TeacherHomeworkController : Controller
{
    private const int MaxQuestions = 1000;

    private readonly ApplicationDbContext _db;
    private readonly HomeworkEntrySync _sync;
    private readonly NotificationService _notify;
    private readonly FileStore _files;

    public TeacherHomeworkController(ApplicationDbContext db, HomeworkEntrySync sync, NotificationService notify, FileStore files)
    {
        _db = db;
        _sync = sync;
        _notify = notify;
        _files = files;
    }

    // Kimlik her istekte oturumdan alınır; öğretmen yalnızca kendi ödevlerine erişir.
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ======================= LİSTE =======================
    public async Task<IActionResult> Index()
    {
        var me = Me;
        var items = await _db.Homeworks
            .Where(h => h.TeacherId == me && !h.IsTemplate)
            .OrderByDescending(h => h.DueDate).ThenByDescending(h => h.Id)
            .Select(h => new HomeworkListRow
            {
                Id = h.Id,
                Title = h.Title,
                TopicName = h.Topic != null ? h.Topic.Name : null,
                DueDate = h.DueDate,
                IsCancelled = h.IsCancelled,
                Total = h.Assignments.Count,
                Waiting = h.Assignments.Count(a => a.Status == HomeworkStatus.Pending),
                ToReview = h.Assignments.Count(a => a.Status == HomeworkStatus.Submitted || a.Status == HomeworkStatus.Late),
                Approved = h.Assignments.Count(a => a.Status == HomeworkStatus.Approved),
                NeedsFix = h.Assignments.Count(a => a.Status == HomeworkStatus.Redo || a.Status == HomeworkStatus.Incomplete)
            })
            .ToListAsync();

        return View(items);
    }

    // ======================= OLUŞTUR =======================
    [HttpGet]
    public async Task<IActionResult> Create(int? templateId)
    {
        var model = new HomeworkFormViewModel { DueDate = Clock.Now.Date.AddDays(3).AddHours(18) };

        // Şablondan başlanırsa alanlar hazır gelir (teslim tarihi ve öğrenciler her seferinde yeniden seçilir)
        if (templateId.HasValue)
        {
            var me = Me;
            var tpl = await _db.Homeworks.AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == templateId.Value && h.IsTemplate && h.TeacherId == me);
            if (tpl is not null)
            {
                model.Title = tpl.Title;
                model.TopicId = tpl.TopicId;
                model.QuestionCount = tpl.QuestionCount;
                model.Source = tpl.Source;
                model.PageInfo = tpl.PageInfo;
                model.Description = tpl.Description;
            }
        }

        await FillFormAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Create(HomeworkFormViewModel model)
    {
        var me = Me;
        var allowed = await AllowedStudentsAsync();
        var allowedIds = allowed.Select(s => s.Id).ToHashSet();

        var title = model.Title?.Trim();
        if (string.IsNullOrEmpty(title))
            ModelState.AddModelError("", "Ödev başlığı gerekli.");
        else if (title.Length > 150)
            ModelState.AddModelError("", "Başlık en fazla 150 karakter olabilir.");

        if (model.DueDate is null)
            ModelState.AddModelError("", "Teslim tarihi gerekli.");
        else if (model.DueDate.Value <= Clock.Now)
            ModelState.AddModelError("", "Teslim tarihi gelecekte olmalı.");

        if (model.QuestionCount is < 1 or > MaxQuestions)
            ModelState.AddModelError("", $"Soru sayısı 1 ile {MaxQuestions} arasında olmalı.");

        var source = model.Source?.Trim();
        var pageInfo = model.PageInfo?.Trim();
        var description = model.Description?.Trim();
        if (source?.Length > 200) ModelState.AddModelError("", "Kaynak en fazla 200 karakter olabilir.");
        if (pageInfo?.Length > 100) ModelState.AddModelError("", "Sayfa / test bilgisi en fazla 100 karakter olabilir.");
        if (description?.Length > 2000) ModelState.AddModelError("", "Açıklama en fazla 2000 karakter olabilir.");

        if (model.TopicId.HasValue && !await _db.Topics.AnyAsync(t => t.Id == model.TopicId.Value))
            ModelState.AddModelError("", "Seçilen konu bulunamadı.");

        // Yalnızca bu öğretmenle eşleşen, aktif öğrencilere atanabilir (formdaki id'ye güvenilmez).
        var studentIds = model.StudentIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (studentIds.Count == 0)
            ModelState.AddModelError("", "En az bir öğrenci seç.");
        else if (studentIds.Any(id => !allowedIds.Contains(id)))
            ModelState.AddModelError("", "Seçilen öğrencilerden biri sana atanmış değil.");

        if (model.Attachment is { Length: > 0 })
        {
            var attachmentError = await _files.ValidateAsync(model.Attachment);
            if (attachmentError is not null) ModelState.AddModelError("", attachmentError);
        }

        if (!ModelState.IsValid)
        {
            await FillFormAsync(model);
            return View(model);
        }

        // Dosya yalnızca tüm doğrulamalar geçtikten sonra diske yazılır
        var attachmentName = model.Attachment is { Length: > 0 } ? await _files.SaveAsync(model.Attachment) : null;

        var homework = new Homework
        {
            TeacherId = me,
            Title = title!,
            TopicId = model.TopicId,
            QuestionCount = model.QuestionCount,
            Source = string.IsNullOrEmpty(source) ? null : source,
            PageInfo = string.IsNullOrEmpty(pageInfo) ? null : pageInfo,
            Description = string.IsNullOrEmpty(description) ? null : description,
            AttachmentPath = attachmentName,
            DueDate = model.DueDate!.Value,
            Assignments = studentIds.Select(id => new HomeworkAssignment { StudentId = id }).ToList()
        };
        _db.Homeworks.Add(homework);

        // İstenirse aynı içerik şablon olarak da saklanır (aynı başlıklı şablon güncellenir)
        if (model.SaveAsTemplate)
        {
            var tpl = await _db.Homeworks.FirstOrDefaultAsync(h => h.TeacherId == me && h.IsTemplate && h.Title == title);
            if (tpl is null)
            {
                tpl = new Homework { TeacherId = me, Title = title!, IsTemplate = true };
                _db.Homeworks.Add(tpl);
            }
            tpl.TopicId = model.TopicId;
            tpl.QuestionCount = model.QuestionCount;
            tpl.Source = homework.Source;
            tpl.PageInfo = homework.PageInfo;
            tpl.Description = homework.Description;
            tpl.DueDate = homework.DueDate;
        }
        await _db.SaveChangesAsync();

        // Atama kimlikleri kayıttan sonra belli olur; öğrenciler bildirimle haberdar edilir.
        var trCulture = new CultureInfo("tr-TR");
        foreach (var a in homework.Assignments)
            _notify.Add(a.StudentId, "Yeni ödev: " + homework.Title,
                "Teslim: " + homework.DueDate.ToString("d MMMM HH:mm", trCulture),
                Url.Action("Submit", "StudentHomework", new { id = a.Id }));
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Ödev {studentIds.Count} öğrenciye atandı.";
        return RedirectToAction(nameof(Details), new { id = homework.Id });
    }

    // ======================= DETAY =======================
    public async Task<IActionResult> Details(int id)
    {
        var me = Me;
        var model = await _db.Homeworks
            .Where(h => h.Id == id && h.TeacherId == me)
            .Select(h => new HomeworkDetailsViewModel
            {
                Id = h.Id,
                Title = h.Title,
                TopicName = h.Topic != null ? h.Topic.Name : null,
                QuestionCount = h.QuestionCount,
                Source = h.Source,
                PageInfo = h.PageInfo,
                Description = h.Description,
                DueDate = h.DueDate,
                IsCancelled = h.IsCancelled,
                HasAttachment = h.AttachmentPath != null
            })
            .FirstOrDefaultAsync();
        if (model is null) return NotFound();

        var rows = await _db.HomeworkAssignments
            .Where(a => a.HomeworkId == id)
            .OrderBy(a => a.Student.FullName)
            .Select(a => new HomeworkStudentRow
            {
                AssignmentId = a.Id,
                StudentName = a.Student.FullName,
                Status = a.Status,
                SubmittedAt = a.Submission != null ? a.Submission.SubmittedAt : (DateTime?)null,
                IsLate = a.Submission != null && a.Submission.IsLate,
                Correct = a.Submission != null ? a.Submission.Correct : null,
                Wrong = a.Submission != null ? a.Submission.Wrong : null,
                Blank = a.Submission != null ? a.Submission.Blank : null
            })
            .ToListAsync();

        // Teslim zamanı UTC saklanır; ekranda Türkiye saatiyle gösterilir.
        foreach (var r in rows)
            if (r.SubmittedAt.HasValue) r.SubmittedAt = Clock.FromUtc(r.SubmittedAt.Value);

        model.Rows = rows;
        return View(model);
    }

    // ======================= İPTAL =======================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var me = Me;
        var hw = await _db.Homeworks.FirstOrDefaultAsync(h => h.Id == id && h.TeacherId == me);
        if (hw is null) return NotFound();

        hw.IsCancelled = true;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Ödev iptal edildi. Öğrenciler artık görmeyecek.";
        return RedirectToAction(nameof(Index));
    }

    // ======================= ŞABLON SİL =======================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTemplate(int id)
    {
        var me = Me;
        var tpl = await _db.Homeworks.FirstOrDefaultAsync(h => h.Id == id && h.IsTemplate && h.TeacherId == me);
        if (tpl is null) return NotFound();

        _db.Homeworks.Remove(tpl);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Şablon silindi.";
        return RedirectToAction(nameof(Create));
    }

    // ======================= İNCELE =======================
    [HttpGet]
    public async Task<IActionResult> Review(int id)
    {
        var model = await LoadReviewAsync(id);
        if (model is null) return NotFound();
        if (model.SubmittedAt == default)
        {
            TempData["Error"] = "Bu öğrenci ödevi henüz teslim etmedi.";
            return RedirectToAction(nameof(Details), new { id = model.HomeworkId });
        }

        // Daha önce inceleme yapıldıysa formu onunla aç
        var sub = await _db.HomeworkSubmissions.AsNoTracking().FirstAsync(s => s.HomeworkAssignmentId == id);
        model.Comment = sub.TeacherComment;
        model.ScoreText = sub.Score?.ToString("0.##", CultureInfo.InvariantCulture);
        if (model.CurrentStatus is HomeworkStatus.Approved or HomeworkStatus.Redo or HomeworkStatus.Incomplete)
            model.Decision = model.CurrentStatus;
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(HomeworkReviewViewModel input)
    {
        var me = Me;
        var assignment = await _db.HomeworkAssignments
            .Include(a => a.Submission)
            .FirstOrDefaultAsync(a => a.Id == input.AssignmentId && a.Homework.TeacherId == me);
        if (assignment is null) return NotFound();
        if (assignment.Submission is null)
        {
            TempData["Error"] = "Bu öğrenci ödevi henüz teslim etmedi.";
            return RedirectToAction(nameof(Details), new { id = assignment.HomeworkId });
        }

        if (input.Decision is not (HomeworkStatus.Approved or HomeworkStatus.Redo or HomeworkStatus.Incomplete))
            ModelState.AddModelError("", "Bir karar seç: onayla, tekrar yaptır veya eksik olarak işaretle.");

        var comment = input.Comment?.Trim();
        if (comment?.Length > 1000)
            ModelState.AddModelError("", "Yorum en fazla 1000 karakter olabilir.");

        decimal? score = null;
        if (!string.IsNullOrWhiteSpace(input.ScoreText))
        {
            var text = input.ScoreText.Trim().Replace(',', '.');
            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var s) || s < 0 || s > 100)
                ModelState.AddModelError("", "Puan 0 ile 100 arasında bir sayı olmalı.");
            else
                score = s;
        }

        if (!ModelState.IsValid)
        {
            var model = await LoadReviewAsync(input.AssignmentId);
            model!.Decision = input.Decision;
            model.Comment = input.Comment;
            model.ScoreText = input.ScoreText;
            return View(model);
        }

        assignment.Status = input.Decision!.Value;
        assignment.Submission.TeacherComment = string.IsNullOrEmpty(comment) ? null : comment;
        assignment.Submission.Score = score;
        assignment.Submission.ReviewedById = me;
        assignment.Submission.ReviewedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        // Onaylanan ödev öğrencinin soru istatistiğine işlenir; onay kalkarsa geri çekilir.
        var (result, total) = await _sync.SyncAsync(assignment.Id, me);
        var hwTitle = await _db.Homeworks.Where(h => h.Id == assignment.HomeworkId).Select(h => h.Title).FirstAsync();
        var verdict = input.Decision switch
        {
            HomeworkStatus.Approved => "Ödevin onaylandı",
            HomeworkStatus.Redo => "Ödevini tekrar yapman istendi",
            _ => "Ödevin eksik bulundu"
        };
        _notify.Add(assignment.StudentId, verdict + ": " + hwTitle, comment, Url.Action("Index", "StudentHomework"));
        await _db.SaveChangesAsync();

        TempData["Success"] = "İnceleme kaydedildi." + (result switch
        {
            HomeworkSyncResult.Created => $" {total} soru öğrencinin istatistiğine işlendi.",
            HomeworkSyncResult.Updated => $" Öğrencinin istatistiği güncellendi ({total} soru).",
            HomeworkSyncResult.Removed => " Ödev artık onaylı olmadığı için istatistikten çıkarıldı.",
            HomeworkSyncResult.NoTopic => " Ödevde konu seçilmediği için soru istatistiğine işlenmedi.",
            HomeworkSyncResult.NoCount => " Soru sayısı bilinmediği için soru istatistiğine işlenmedi.",
            HomeworkSyncResult.DeletedByStudent => " Öğrenci bu girişi sildiği için istatistiğe yeniden eklenmedi.",
            _ => ""
        });
        return RedirectToAction(nameof(Details), new { id = assignment.HomeworkId });
    }

    // ======================= YARDIMCILAR =======================
    private async Task<HomeworkReviewViewModel?> LoadReviewAsync(int assignmentId)
    {
        var me = Me;
        var model = await _db.HomeworkAssignments
            .Where(a => a.Id == assignmentId && a.Homework.TeacherId == me)
            .Select(a => new HomeworkReviewViewModel
            {
                AssignmentId = a.Id,
                HomeworkId = a.HomeworkId,
                HomeworkTitle = a.Homework.Title,
                StudentName = a.Student.FullName,
                QuestionCount = a.Homework.QuestionCount,
                DueDate = a.Homework.DueDate,
                CurrentStatus = a.Status,
                SubmittedAt = a.Submission != null ? a.Submission.SubmittedAt : default,
                IsLate = a.Submission != null && a.Submission.IsLate,
                Correct = a.Submission != null ? a.Submission.Correct : null,
                Wrong = a.Submission != null ? a.Submission.Wrong : null,
                Blank = a.Submission != null ? a.Submission.Blank : null,
                HasFile = a.Submission != null && a.Submission.FilePath != null
            })
            .FirstOrDefaultAsync();

        if (model is not null && model.SubmittedAt != default)
            model.SubmittedAt = Clock.FromUtc(model.SubmittedAt);
        return model;
    }

    private async Task<List<HomeworkStudentOption>> AllowedStudentsAsync()
    {
        var me = Me;
        // Aynı öğrenci birden çok ders için eşleşmiş olabilir; tek satır döner
        return await _db.Users
            .Where(u => u.IsActive && _db.TeacherStudents.Any(p => p.TeacherId == me && p.StudentId == u.Id))
            .OrderBy(u => u.FullName)
            .Select(u => new HomeworkStudentOption { Id = u.Id, FullName = u.FullName })
            .ToListAsync();
    }

    private async Task FillFormAsync(HomeworkFormViewModel model)
    {
        model.Students = await AllowedStudentsAsync();

        var me = Me;
        model.Templates = await _db.Homeworks
            .Where(h => h.TeacherId == me && h.IsTemplate)
            .OrderBy(h => h.Title)
            .Select(h => new HomeworkTemplateOption { Id = h.Id, Title = h.Title })
            .ToListAsync();

        var topics = await _db.Topics
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Name)
            .Select(t => new { t.CourseId, Course = t.Course.Name, t.Course.ExamType, t.Course.GroupName, t.Id, t.Name })
            .ToListAsync();

        // Önce ders (sınav → grup → ders sırasıyla), sonra o dersin konuları
        model.TopicGroups = topics
            .GroupBy(t => t.CourseId)
            .Select(g => new TopicGroup
            {
                Label = g.First().Course,
                ExamType = g.First().ExamType,
                GroupName = g.First().GroupName,
                Topics = g.Select(t => new TopicOption { Id = t.Id, Name = t.Name }).ToList()
            })
            .OrderBy(g => CourseGrouping.SortKey(g.ExamType, g.GroupName, g.Label), CourseGrouping.Comparer)
            .ToList();
    }
}
