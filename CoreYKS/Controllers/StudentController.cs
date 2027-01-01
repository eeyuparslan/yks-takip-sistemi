using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Student)]
public class StudentController : Controller
{
    private static readonly CultureInfo Tr = new("tr-TR");

    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly NotificationService _notify;

    public StudentController(ApplicationDbContext db, IConfiguration config, NotificationService notify)
    {
        _db = db;
        _config = config;
        _notify = notify;
    }

    // Her istekte kimlik sunucuda oturumdan alınır; öğrenci yalnızca kendi verisine erişir.
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private int EditHours => _config.GetValue("Ogrenci:GirisDuzenlemeSaati", 24);
    private int BackDays => _config.GetValue("Ogrenci:GeriyeDonukGun", 7);

    // ======================= ANA SAYFA =======================
    public async Task<IActionResult> Index()
    {
        var today = Clock.Today;
        var me = Me;

        var model = new StudentHomeViewModel
        {
            FullName = (HttpContext.Items["CurrentUser"] as ApplicationUser)?.FullName ?? User.Identity?.Name ?? ""
        };

        // Son 7 gün
        var from = today.AddDays(-6);
        var rows = await _db.QuestionEntries
            .Where(q => q.StudentId == me && q.EntryDate >= from && q.EntryDate <= today)
            .Select(q => new { q.EntryDate, q.TotalQuestions, q.Correct })
            .ToListAsync();

        model.TodayTotal = rows.Where(r => r.EntryDate == today).Sum(r => r.TotalQuestions);

        for (var i = 6; i >= 0; i--)
        {
            var d = today.AddDays(-i);
            model.Last7.Add(new DayBar
            {
                Label = d.ToString("ddd", Tr),
                IsToday = i == 0,
                Total = rows.Where(r => r.EntryDate == d).Sum(r => r.TotalQuestions)
            });
        }
        model.Last7Total = rows.Sum(r => r.TotalQuestions);
        var goals = await _db.Users.Where(u => u.Id == me)
            .Select(u => new { u.WeeklyQuestionGoal, u.TargetNet }).FirstOrDefaultAsync();
        model.WeeklyGoal = goals?.WeeklyQuestionGoal;
        model.TargetNet = goals?.TargetNet;

        // Doğru oranı yalnızca ayrıntı (doğru/yanlış/boş) girilen kayıtlardan hesaplanır
        var detailed = rows.Where(r => r.Correct.HasValue).ToList();
        var detailedTotal = detailed.Sum(r => r.TotalQuestions);
        if (detailedTotal > 0)
            model.Last7CorrectRate = (int)Math.Round(detailed.Sum(r => r.Correct ?? 0) * 100.0 / detailedTotal);

        // Konu ilerlemesi
        model.TopicsTotal = await _db.Topics.CountAsync();
        var statusCounts = await _db.StudentTopicStatuses.Where(s => s.StudentId == me)
            .GroupBy(s => s.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        model.TopicsCompleted = statusCounts.Where(x => x.Key == TopicProgress.Completed).Sum(x => x.Count);
        model.TopicsInProgress = statusCounts.Where(x => x.Key == TopicProgress.InProgress).Sum(x => x.Count);
        model.TopicsNotStarted = Math.Max(0, model.TopicsTotal - model.TopicsCompleted - model.TopicsInProgress);

        // Bekleyen ödevler
        model.Upcoming = await _db.HomeworkAssignments
            .Where(a => a.StudentId == me && (a.Status == HomeworkStatus.Pending || a.Status == HomeworkStatus.Redo || a.Status == HomeworkStatus.Incomplete) && !a.Homework.IsCancelled)
            .OrderBy(a => a.Homework.DueDate)
            .Take(3)
            .Select(a => new HomeworkItem
            {
                Title = a.Homework.Title,
                DueDate = a.Homework.DueDate,
                QuestionCount = a.Homework.QuestionCount
            }).ToListAsync();

        // Son 5 deneme
        var nets = await ExamQueries.NetsByStudentAsync(_db, new List<string> { me });
        if (nets.TryGetValue(me, out var myNets)) model.RecentExams = myNets.TakeLast(5).ToList();

        return View(model);
    }

    // ======================= HEDEF =======================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetGoal(int? goal)
    {
        // Boş veya 0 gönderilirse hedef kaldırılır
        if (goal is < 0 or > 2000)
        {
            TempData["Error"] = "Hedef 0 ile 2000 arasında olmalı.";
            return RedirectToAction(nameof(Index));
        }

        var me = Me;
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == me);
        if (user is null) return NotFound();

        user.WeeklyQuestionGoal = goal is null or 0 ? null : goal;
        await _db.SaveChangesAsync();

        TempData["Success"] = user.WeeklyQuestionGoal is null ? "Hedef kaldırıldı." : "Hedef kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetNetGoal(string? target)
    {
        decimal? value = null;
        if (!string.IsNullOrWhiteSpace(target))
        {
            // Virgül ve nokta ikisi de kabul edilir
            var text = target.Trim().Replace(',', '.');
            if (!decimal.TryParse(text, System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture, out var v) || v < 0 || v > 200)
            {
                TempData["Error"] = "Net hedefi 0 ile 200 arasında bir sayı olmalı.";
                return RedirectToAction(nameof(Index));
            }
            value = v == 0 ? null : decimal.Round(v, 2);
        }

        var me = Me;
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == me);
        if (user is null) return NotFound();

        user.TargetNet = value;
        await _db.SaveChangesAsync();

        TempData["Success"] = value is null ? "Net hedefi kaldırıldı." : "Net hedefi kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    // ======================= SORU GİRİŞİ =======================
    [HttpGet]
    public async Task<IActionResult> Entry(int? topicId)
    {
        var model = new EntryFormViewModel { EntryDate = Clock.Today };

        // Hızlı giriş: son kullanılan konu ve kaynak hatırlanır
        var last = await _db.QuestionEntries.Where(q => q.StudentId == Me)
            .OrderByDescending(q => q.Id).Select(q => new { q.TopicId, q.Source }).FirstOrDefaultAsync();
        model.TopicId = topicId ?? last?.TopicId;
        model.Source = last?.Source;

        await FillEntryAsync(model);
        return View("Entry", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Entry(EntryFormViewModel model)
    {
        await ValidateEntryAsync(model);
        if (!ModelState.IsValid)
        {
            await FillEntryAsync(model);
            return View("Entry", model);
        }

        var hasDetail = HasDetail(model);
        var entry = new QuestionEntry
        {
            StudentId = Me,
            TopicId = model.TopicId!.Value,
            EntryDate = model.EntryDate,
            TotalQuestions = model.TotalQuestions!.Value,
            Correct = hasDetail ? model.Correct ?? 0 : null,
            Wrong = hasDetail ? model.Wrong ?? 0 : null,
            Blank = hasDetail ? model.Blank ?? 0 : null,
            DurationMinutes = model.DurationMinutes,
            Source = Clean(model.Source),
            Note = Clean(model.Note),
            Difficulty = model.Difficulty,
            PageInfo = Clean(model.PageInfo),
            MistakeReason = MistakeFor(model, hasDetail)
        };
        _db.QuestionEntries.Add(entry);

        // Konu durumunu güncelle: son çalışma tarihi ve "Çalışılıyor"
        var status = await GetOrCreateStatusAsync(entry.TopicId);
        var entryDate = entry.EntryDate.ToDateTime(TimeOnly.MinValue);
        if (status.LastStudiedAt is null || status.LastStudiedAt < entryDate) status.LastStudiedAt = entryDate;
        if (status.Status == TopicProgress.NotStarted) status.Status = TopicProgress.InProgress;

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Kaydedildi: {entry.TotalQuestions} soru.";
        return RedirectToAction(nameof(Entry));
    }

    [HttpGet]
    public async Task<IActionResult> EditEntry(int id)
    {
        var entry = await _db.QuestionEntries.FirstOrDefaultAsync(q => q.Id == id && q.StudentId == Me);
        if (entry is null) return NotFound();

        if (!IsEditable(entry))
        {
            TempData["Error"] = $"Girişler yalnızca {EditHours} saat içinde düzenlenebilir.";
            return RedirectToAction(nameof(Entry));
        }

        var model = new EntryFormViewModel
        {
            Id = entry.Id,
            TopicId = entry.TopicId,
            EntryDate = entry.EntryDate,
            TotalQuestions = entry.TotalQuestions,
            Correct = entry.Correct,
            Wrong = entry.Wrong,
            Blank = entry.Blank,
            DurationMinutes = entry.DurationMinutes,
            Source = entry.Source,
            Note = entry.Note,
            Difficulty = entry.Difficulty,
            MistakeReason = entry.MistakeReason,
            PageInfo = entry.PageInfo
        };
        await FillEntryAsync(model);
        return View("Entry", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditEntry(EntryFormViewModel model)
    {
        var entry = model.Id is int id
            ? await _db.QuestionEntries.FirstOrDefaultAsync(q => q.Id == id && q.StudentId == Me) : null;
        if (entry is null) return NotFound();

        if (!IsEditable(entry))
        {
            TempData["Error"] = $"Girişler yalnızca {EditHours} saat içinde düzenlenebilir.";
            return RedirectToAction(nameof(Entry));
        }

        await ValidateEntryAsync(model);
        if (!ModelState.IsValid)
        {
            await FillEntryAsync(model);
            return View("Entry", model);
        }

        // Değişiklik geçmişi
        _db.QuestionEntryHistories.Add(new QuestionEntryHistory
        {
            QuestionEntryId = entry.Id,
            Action = "Updated",
            OldValuesJson = Snapshot(entry),
            ChangedById = Me
        });

        var hasDetail = HasDetail(model);
        var oldTopicId = entry.TopicId;
        entry.TopicId = model.TopicId!.Value;
        entry.EntryDate = model.EntryDate;
        entry.TotalQuestions = model.TotalQuestions!.Value;
        entry.Correct = hasDetail ? model.Correct ?? 0 : null;
        entry.Wrong = hasDetail ? model.Wrong ?? 0 : null;
        entry.Blank = hasDetail ? model.Blank ?? 0 : null;
        entry.DurationMinutes = model.DurationMinutes;
        entry.Source = Clean(model.Source);
        entry.Note = Clean(model.Note);
        entry.Difficulty = model.Difficulty;
        entry.PageInfo = Clean(model.PageInfo);
        entry.MistakeReason = MistakeFor(model, hasDetail);
        entry.UpdatedAt = DateTime.UtcNow;

        var status = await GetOrCreateStatusAsync(entry.TopicId);
        if (status.Status == TopicProgress.NotStarted) status.Status = TopicProgress.InProgress;
        await _db.SaveChangesAsync();

        await RefreshLastStudiedAsync(entry.TopicId);
        if (oldTopicId != entry.TopicId) await RefreshLastStudiedAsync(oldTopicId);

        TempData["Success"] = "Giriş güncellendi.";
        return RedirectToAction(nameof(Entry));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEntry(int id)
    {
        var entry = await _db.QuestionEntries.FirstOrDefaultAsync(q => q.Id == id && q.StudentId == Me);
        if (entry is null) return NotFound();

        if (!IsEditable(entry))
        {
            TempData["Error"] = $"Girişler yalnızca {EditHours} saat içinde silinebilir.";
            return RedirectToAction(nameof(Entry));
        }

        _db.QuestionEntryHistories.Add(new QuestionEntryHistory
        {
            QuestionEntryId = entry.Id,
            Action = "Deleted",
            OldValuesJson = Snapshot(entry),
            ChangedById = Me
        });
        entry.IsDeleted = true;   // yumuşak silme
        entry.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await RefreshLastStudiedAsync(entry.TopicId);

        TempData["Success"] = "Giriş silindi.";
        return RedirectToAction(nameof(Entry));
    }

    // ======================= KONU TAKİBİ =======================
    public async Task<IActionResult> Topics(int? course)
    {
        var topics = await _db.Topics
            .OrderBy(t => t.CourseId).ThenBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new { t.Id, t.Name, t.CourseId, CourseName = t.Course.Name, t.Course.ExamType, t.Course.GroupName })
            .ToListAsync();

        var stats = await _db.QuestionEntries.Where(q => q.StudentId == Me)
            .GroupBy(q => q.TopicId)
            .Select(g => new
            {
                TopicId = g.Key,
                Solved = g.Sum(x => x.TotalQuestions),
                DetailedSolved = g.Sum(x => x.Correct != null ? x.TotalQuestions : 0),
                Correct = g.Sum(x => x.Correct ?? 0)
            })
            .ToDictionaryAsync(x => x.TopicId);
        var statuses = await _db.StudentTopicStatuses.Where(s => s.StudentId == Me)
            .ToDictionaryAsync(s => s.TopicId);

        var model = new StudentTopicsViewModel();
        foreach (var g in topics.GroupBy(t => t.CourseId))
        {
            var first = g.First();
            var group = new StudentCourseGroup
            {
                CourseId = g.Key, Label = first.CourseName, ExamType = first.ExamType, GroupName = first.GroupName
            };
            foreach (var t in g)
            {
                stats.TryGetValue(t.Id, out var st);
                statuses.TryGetValue(t.Id, out var ss);
                group.Topics.Add(new StudentTopicRow
                {
                    TopicId = t.Id,
                    Name = t.Name,
                    Status = ss?.Status ?? TopicProgress.NotStarted,
                    Verified = ss?.TeacherVerified ?? false,
                    Solved = st?.Solved ?? 0,
                    SuccessRate = st is { DetailedSolved: > 0 } ? (int)Math.Round(st.Correct * 100.0 / st.DetailedSolved) : null,
                    LastStudiedAt = ss?.LastStudiedAt
                });
            }
            model.Courses.Add(group);
        }

        // Sınav → grup → ders sırası (TYT → Fen Bilimleri → Fizik, Kimya, Biyoloji ...)
        model.Courses = model.Courses
            .OrderBy(c => CourseGrouping.SortKey(c.ExamType, c.GroupName, c.Label), CourseGrouping.Comparer).ToList();
        if (course is int cid && model.Courses.Any(c => c.CourseId == cid)) model.SelectedCourseId = cid;

        var all = model.Courses.SelectMany(c => c.Topics).ToList();
        model.Total = all.Count;
        model.Completed = all.Count(t => t.Status == TopicProgress.Completed);
        model.InProgress = all.Count(t => t.Status == TopicProgress.InProgress);
        return View(model);
    }

    public async Task<IActionResult> Topic(int id)
    {
        var topic = await _db.Topics.Where(t => t.Id == id)
            .Select(t => new { t.Id, t.Name, t.CourseId, CourseName = t.Course.Name }).FirstOrDefaultAsync();
        if (topic is null) return NotFound();

        var status = await _db.StudentTopicStatuses.FirstOrDefaultAsync(s => s.StudentId == Me && s.TopicId == id);
        var entries = await _db.QuestionEntries.Where(q => q.StudentId == Me && q.TopicId == id)
            .OrderByDescending(q => q.EntryDate).ThenByDescending(q => q.Id)
            .Select(q => new EntryRow
            {
                Id = q.Id,
                Date = q.EntryDate,
                TopicName = topic.Name,
                CourseName = topic.CourseName,
                Total = q.TotalQuestions,
                Correct = q.Correct,
                Wrong = q.Wrong,
                Blank = q.Blank,
                DurationMinutes = q.DurationMinutes,
                Source = q.Source,
                Note = q.Note,
                Difficulty = q.Difficulty,
                MistakeReason = q.MistakeReason,
                PageInfo = q.PageInfo,
                CreatedAt = q.CreatedAt
            }).ToListAsync();

        var detailed = entries.Where(e => e.HasDetail).ToList();
        var detailedTotal = detailed.Sum(e => e.Total);

        return View(new StudentTopicDetailViewModel
        {
            TopicId = topic.Id,
            TopicName = topic.Name,
            CourseName = topic.CourseName,
            CourseId = topic.CourseId,
            Status = status?.Status ?? TopicProgress.NotStarted,
            Verified = status?.TeacherVerified ?? false,
            LastStudiedAt = status?.LastStudiedAt,
            Solved = entries.Sum(e => e.Total),
            Correct = detailed.Sum(e => e.Correct ?? 0),
            Wrong = detailed.Sum(e => e.Wrong ?? 0),
            Blank = detailed.Sum(e => e.Blank ?? 0),
            SuccessRate = detailedTotal > 0 ? (int)Math.Round(detailed.Sum(e => e.Correct ?? 0) * 100.0 / detailedTotal) : null,
            Entries = entries
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int topicId, TopicProgress? status, string? returnUrl)
    {
        if (!await _db.Topics.AnyAsync(t => t.Id == topicId)) return NotFound();

        if (status is null || !Enum.IsDefined(status.Value))
        {
            TempData["Error"] = "Bir durum seçmelisin.";
            return RedirectBack(returnUrl, topicId);
        }

        var s = await GetOrCreateStatusAsync(topicId);
        var becameCompleted = s.Status != TopicProgress.Completed && status.Value == TopicProgress.Completed;
        s.Status = status.Value;
        // Öğrenci durumu değiştirirse öğretmen onayı geçersiz olur
        s.TeacherVerified = false;
        s.VerifiedById = null;
        s.VerifiedAt = null;
        await _db.SaveChangesAsync();

        if (becameCompleted) await NotifyTeachersAsync(topicId);

        TempData["Success"] = "Konu durumu güncellendi.";
        return RedirectBack(returnUrl, topicId);
    }

    // "Tamamlandı" işaretlenen konuyu eşleşmiş öğretmenlere bildirir (okunmamış aynı bildirim varsa tekrarlanmaz)
    private async Task NotifyTeachersAsync(int topicId)
    {
        var me = Me;
        // Yalnızca bu konunun dersinden sorumlu öğretmenler (ya da tüm derslerden sorumlu olanlar) bilgilendirilir
        var courseId = await _db.Topics.Where(t => t.Id == topicId).Select(t => (int?)t.CourseId).FirstOrDefaultAsync();
        if (courseId is null) return;
        var teacherIds = await TeacherCoverage.TeachersCoveringAsync(_db, me, courseId.Value);
        if (teacherIds.Count == 0) return;

        var topicName = await _db.Topics.Where(t => t.Id == topicId).Select(t => t.Name).FirstOrDefaultAsync();
        if (topicName is null) return;
        var studentName = await _db.Users.Where(u => u.Id == me).Select(u => u.FullName).FirstAsync();

        var link = Url.Action("Student", "Teacher", new { id = me, course = courseId.Value }) + "#topic-" + topicId;
        foreach (var teacherId in teacherIds)
        {
            var exists = await _db.Notifications.AnyAsync(n => n.UserId == teacherId && !n.IsRead && n.LinkUrl == link);
            if (!exists) _notify.Add(teacherId, studentName + ": " + topicName + " tamamlandı", "Onayını bekliyor.", link);
        }
        await _db.SaveChangesAsync();
    }

    // ======================= YARDIMCILAR =======================
    private IActionResult RedirectBack(string? returnUrl, int topicId) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : LocalRedirect(Url.Action(nameof(Topics))! + "#topic-" + topicId);

    // Yanlış nedeni yalnızca doğru/yanlış/boş girilmiş ve yanlış sayısı 0'dan büyükse anlamlıdır
    private static string? MistakeFor(EntryFormViewModel m, bool hasDetail)
        => hasDetail && (m.Wrong ?? 0) > 0 ? Clean(m.MistakeReason) : null;

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static bool HasDetail(EntryFormViewModel m) => m.Correct.HasValue || m.Wrong.HasValue || m.Blank.HasValue;

    private bool IsEditable(QuestionEntry e) => DateTime.UtcNow - e.CreatedAt < TimeSpan.FromHours(EditHours);

    private static string Snapshot(QuestionEntry e) => JsonSerializer.Serialize(new
    {
        e.TopicId,
        EntryDate = e.EntryDate.ToString("yyyy-MM-dd"),
        e.TotalQuestions,
        e.Correct,
        e.Wrong,
        e.Blank,
        e.DurationMinutes,
        e.Source,
        e.Note,
        e.Difficulty,
        e.MistakeReason,
        e.PageInfo
    });

    private async Task<StudentTopicStatus> GetOrCreateStatusAsync(int topicId)
    {
        var s = await _db.StudentTopicStatuses.FirstOrDefaultAsync(x => x.StudentId == Me && x.TopicId == topicId);
        if (s is null)
        {
            s = new StudentTopicStatus { StudentId = Me, TopicId = topicId };
            _db.StudentTopicStatuses.Add(s);
        }
        return s;
    }

    private async Task RefreshLastStudiedAsync(int topicId)
    {
        var last = await _db.QuestionEntries.Where(q => q.StudentId == Me && q.TopicId == topicId)
            .MaxAsync(q => (DateOnly?)q.EntryDate);
        var s = await _db.StudentTopicStatuses.FirstOrDefaultAsync(x => x.StudentId == Me && x.TopicId == topicId);
        if (s is not null)
        {
            s.LastStudiedAt = last?.ToDateTime(TimeOnly.MinValue);
            await _db.SaveChangesAsync();
        }
    }

    private async Task ValidateEntryAsync(EntryFormViewModel model)
    {
        if (model.TopicId is int tid && !await _db.Topics.AnyAsync(t => t.Id == tid))
            ModelState.AddModelError(nameof(model.TopicId), "Seçilen konu bulunamadı.");

        var today = Clock.Today;
        if (model.EntryDate > today)
            ModelState.AddModelError(nameof(model.EntryDate), "Gelecek bir tarih giremezsin.");
        else if (model.EntryDate < today.AddDays(-BackDays))
            ModelState.AddModelError(nameof(model.EntryDate), $"En fazla {BackDays} gün öncesine giriş yapabilirsin.");

        // Yanlış nedeni yalnızca tanımlı listeden seçilebilir
        if (!string.IsNullOrWhiteSpace(model.MistakeReason) && !Labels.MistakeReasons.Contains(model.MistakeReason.Trim()))
            ModelState.AddModelError(nameof(model.MistakeReason), "Yanlış nedeni listeden seçilmeli.");

        // Ayrıntı girildiyse: doğru + yanlış + boş = soru sayısı
        if (model.TotalQuestions is int total && HasDetail(model))
        {
            var sum = (model.Correct ?? 0) + (model.Wrong ?? 0) + (model.Blank ?? 0);
            if (sum != total)
                ModelState.AddModelError("", $"Doğru, yanlış ve boş toplamı ({sum}) soru sayısına ({total}) eşit olmalı.");
        }
    }

    private async Task FillEntryAsync(EntryFormViewModel model)
    {
        model.EditHours = EditHours;

        // Öğrencinin daha önce yazdığı kitap/kaynaklar (en son kullanılanlar önce) → öneri listesi
        model.KnownSources = (await _db.QuestionEntries
                .Where(q => q.StudentId == Me && !q.IsDeleted && q.Source != null && q.Source != "")
                .OrderByDescending(q => q.Id).Select(q => q.Source!).Take(200).ToListAsync())
            .Distinct(StringComparer.CurrentCultureIgnoreCase).Take(15).ToList();

        var rows = await _db.Topics
            .OrderBy(t => t.CourseId).ThenBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new { t.Id, t.Name, t.CourseId, CourseName = t.Course.Name, t.Course.ExamType, t.Course.GroupName })
            .ToListAsync();

        // Dersler sınav → grup → ders sırasıyla; ders seçimi grup başlıkları altında görünür
        model.TopicGroups = rows.GroupBy(r => r.CourseId).Select(g => new TopicGroup
        {
            Label = g.First().CourseName,
            ExamType = g.First().ExamType,
            GroupName = g.First().GroupName,
            Topics = g.Select(x => new TopicOption { Id = x.Id, Name = x.Name }).ToList()
        }).OrderBy(g => CourseGrouping.SortKey(g.ExamType, g.GroupName, g.Label), CourseGrouping.Comparer).ToList();

        var recent = await _db.QuestionEntries.Where(q => q.StudentId == Me)
            .OrderByDescending(q => q.EntryDate).ThenByDescending(q => q.Id).Take(10)
            .Select(q => new EntryRow
            {
                Id = q.Id,
                Date = q.EntryDate,
                TopicName = q.Topic.Name,
                CourseName = q.Topic.Course.Name,
                Total = q.TotalQuestions,
                Correct = q.Correct,
                Wrong = q.Wrong,
                Blank = q.Blank,
                Source = q.Source,
                CreatedAt = q.CreatedAt
            }).ToListAsync();
        foreach (var r in recent) r.CanEdit = DateTime.UtcNow - r.CreatedAt < TimeSpan.FromHours(EditHours);
        model.Recent = recent;
    }
}
