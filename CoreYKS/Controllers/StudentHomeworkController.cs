using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Student)]
public class StudentHomeworkController : Controller
{
    private const int MaxCount = 1000;
    private const int DoneLimit = 20;

    private readonly ApplicationDbContext _db;

    private readonly NotificationService _notify;
    private readonly FileStore _files;

    public StudentHomeworkController(ApplicationDbContext db, NotificationService notify, FileStore files)
    {
        _db = db;
        _notify = notify;
        _files = files;
    }

    // Öğrenci yalnızca kendisine atanmış ödevleri görür.
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ======================= LİSTE =======================
    public async Task<IActionResult> Index()
    {
        var me = Me;
        var rows = await _db.HomeworkAssignments
            .Where(a => a.StudentId == me && !a.Homework.IsCancelled && !a.Homework.IsTemplate)
            .OrderBy(a => a.Homework.DueDate)
            .Select(a => new StudentHomeworkRow
            {
                AssignmentId = a.Id,
                Title = a.Homework.Title,
                TopicName = a.Homework.Topic != null ? a.Homework.Topic.Name : null,
                QuestionCount = a.Homework.QuestionCount,
                Source = a.Homework.Source,
                PageInfo = a.Homework.PageInfo,
                DueDate = a.Homework.DueDate,
                Status = a.Status,
                TeacherComment = a.Submission != null ? a.Submission.TeacherComment : null,
                Score = a.Submission != null ? a.Submission.Score : null
            })
            .ToListAsync();

        return View(new StudentHomeworkListViewModel
        {
            Open = rows.Where(r => HomeworkLabels.IsOpenForStudent(r.Status)).ToList(),
            Waiting = rows.Where(r => HomeworkLabels.NeedsReview(r.Status)).ToList(),
            Done = rows.Where(r => r.Status == HomeworkStatus.Approved)
                       .OrderByDescending(r => r.DueDate).Take(DoneLimit).ToList()
        });
    }

    // ======================= TESLİM =======================
    [HttpGet]
    public async Task<IActionResult> Submit(int id)
    {
        var model = await LoadAsync(id);
        if (model is null) return NotFound();
        if (!HomeworkLabels.IsOpenForStudent(model.Status))
            return AlreadyHandled(model.Status);

        // Tekrar yap / eksik durumunda önceki girişle aç
        var previous = await _db.HomeworkSubmissions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.HomeworkAssignmentId == id);
        if (previous is not null)
        {
            model.Correct = previous.Correct;
            model.Wrong = previous.Wrong;
            model.Blank = previous.Blank;
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Submit(StudentHomeworkSubmitViewModel input)
    {
        var me = Me;
        var assignment = await _db.HomeworkAssignments
            .Include(a => a.Homework)
            .Include(a => a.Submission)
            .FirstOrDefaultAsync(a => a.Id == input.AssignmentId && a.StudentId == me && !a.Homework.IsCancelled);
        if (assignment is null) return NotFound();
        if (!HomeworkLabels.IsOpenForStudent(assignment.Status))
            return AlreadyHandled(assignment.Status);

        var qc = assignment.Homework.QuestionCount;
        int? correct = null, wrong = null, blank = null;

        // Doğru / yanlış / boş isteğe bağlı; en az biri girildiyse tutarlılık aranır.
        if (input.Correct.HasValue || input.Wrong.HasValue || input.Blank.HasValue)
        {
            correct = input.Correct ?? 0;
            wrong = input.Wrong ?? 0;
            blank = input.Blank;

            if (correct < 0 || wrong < 0 || blank < 0 || correct > MaxCount || wrong > MaxCount || blank > MaxCount)
                ModelState.AddModelError("", $"Sayılar 0 ile {MaxCount} arasında olmalı.");
            else if (qc.HasValue)
            {
                if (blank is null) blank = qc.Value - correct - wrong;
                if (blank < 0)
                    ModelState.AddModelError("", $"Doğru + yanlış ({correct + wrong}) ödevdeki soru sayısından ({qc}) fazla.");
                else if (correct + wrong + blank != qc)
                    ModelState.AddModelError("", $"Doğru + yanlış + boş ({correct + wrong + blank}) ödevdeki soru sayısına ({qc}) eşit olmalı.");
            }
            else
                blank ??= 0;
        }

        if (input.Upload is { Length: > 0 })
        {
            var fileError = await _files.ValidateAsync(input.Upload);
            if (fileError is not null) ModelState.AddModelError("", fileError);
        }

        if (!ModelState.IsValid)
        {
            var model = await LoadAsync(input.AssignmentId);
            model!.Correct = input.Correct;
            model.Wrong = input.Wrong;
            model.Blank = input.Blank;
            return View(model);
        }

        var sub = assignment.Submission;
        // Geç teslim bilgisi ilk teslimde belirlenir; "tekrar yap" sonrası yeniden teslim bunu değiştirmez.
        var isLate = sub?.IsLate ?? Clock.Now > assignment.Homework.DueDate;

        if (sub is null)
        {
            sub = new HomeworkSubmission { HomeworkAssignmentId = assignment.Id };
            _db.HomeworkSubmissions.Add(sub);
        }
        // Yeni dosya seçildiyse eskisi değiştirilir (eski dosya kayıttan sonra silinir)
        string? oldFile = null;
        if (input.Upload is { Length: > 0 })
        {
            oldFile = sub.FilePath;
            sub.FilePath = await _files.SaveAsync(input.Upload);
        }
        sub.Correct = correct;
        sub.Wrong = wrong;
        sub.Blank = blank;
        sub.SubmittedAt = DateTime.UtcNow;
        sub.IsLate = isLate;
        // Önceki inceleme geçersiz; yorum öğrenci görsün diye kalır, yeni incelemede güncellenir.
        sub.Score = null;
        sub.ReviewedById = null;
        sub.ReviewedAt = null;

        assignment.Status = isLate ? HomeworkStatus.Late : HomeworkStatus.Submitted;
        await _db.SaveChangesAsync();
        if (oldFile is not null) _files.Delete(oldFile);

        var studentName = await _db.Users.Where(u => u.Id == me).Select(u => u.FullName).FirstAsync();
        _notify.Add(assignment.Homework.TeacherId, studentName + " ödevi teslim etti",
            assignment.Homework.Title + (isLate ? " (geç teslim)" : ""),
            Url.Action("Review", "TeacherHomework", new { id = assignment.Id }));
        await _db.SaveChangesAsync();

        TempData["Success"] = isLate ? "Ödev geç teslim olarak kaydedildi." : "Ödevin teslim edildi.";
        return RedirectToAction(nameof(Index));
    }

    // ======================= YARDIMCILAR =======================
    private IActionResult AlreadyHandled(HomeworkStatus status)
    {
        TempData["Error"] = status == HomeworkStatus.Approved
            ? "Bu ödev onaylandı, değişiklik yapılamaz."
            : "Bu ödevi zaten teslim ettin; öğretmenin inceleyecek.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<StudentHomeworkSubmitViewModel?> LoadAsync(int assignmentId)
    {
        var me = Me;
        return await _db.HomeworkAssignments
            .Where(a => a.Id == assignmentId && a.StudentId == me && !a.Homework.IsCancelled)
            .Select(a => new StudentHomeworkSubmitViewModel
            {
                AssignmentId = a.Id,
                Title = a.Homework.Title,
                TopicName = a.Homework.Topic != null ? a.Homework.Topic.Name : null,
                Description = a.Homework.Description,
                HomeworkId = a.HomeworkId,
                HasAttachment = a.Homework.AttachmentPath != null,
                HasOwnFile = a.Submission != null && a.Submission.FilePath != null,
                Source = a.Homework.Source,
                PageInfo = a.Homework.PageInfo,
                QuestionCount = a.Homework.QuestionCount,
                DueDate = a.Homework.DueDate,
                Status = a.Status,
                TeacherComment = a.Submission != null ? a.Submission.TeacherComment : null
            })
            .FirstOrDefaultAsync();
    }
}
