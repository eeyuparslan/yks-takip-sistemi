using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

[Authorize(Roles = Roles.Teacher)]
public class TeacherController : Controller
{
    private const int PageSize = 20;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _config;
    private readonly NotificationService _notify;

    public TeacherController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IConfiguration config, NotificationService notify)
    {
        _db = db;
        _userManager = userManager;
        _config = config;
        _notify = notify;
    }

    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private int InactiveDefault => _config.GetValue("Ogretmen:GirisYokGun", 3);

    private sealed record BaseStudent(string Id, string FullName, string UserName, bool IsActive);

    // ======================= PANEL =======================
    public async Task<IActionResult> Index()
    {
        var students = await LoadStudentsAsync();
        var rows = await BuildRowsAsync(students);
        var days = InactiveDefault;

        var needAttention = rows.Where(r => r.IsActive && (r.DaysSince == null || r.DaysSince >= days)).ToList();

        return View(new TeacherHomeViewModel
        {
            StudentCount = students.Count,
            InactiveDays = days,
            InactiveCount = needAttention.Count,
            Attention = needAttention.OrderByDescending(r => r.DaysSince ?? int.MaxValue).ThenBy(r => r.FullName).Take(6).ToList()
        });
    }

    // ======================= ÖĞRENCİ LİSTESİ =======================
    public async Task<IActionResult> Students(string? search, int? inactiveDays, int page = 1)
    {
        var students = await LoadStudentsAsync(search);
        var rows = await BuildRowsAsync(students);

        if (inactiveDays is int d && d > 0)
        {
            rows = rows.Where(r => r.DaysSince == null || r.DaysSince >= d)
                       .OrderByDescending(r => r.DaysSince ?? int.MaxValue).ThenBy(r => r.FullName).ToList();
        }

        var total = rows.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        return View(new TeacherStudentsViewModel
        {
            Items = rows.Skip((page - 1) * PageSize).Take(PageSize).ToList(),
            Search = search,
            InactiveDays = inactiveDays is > 0 ? inactiveDays : null,
            Page = page,
            PageSize = PageSize,
            TotalPages = totalPages,
            TotalCount = total
        });
    }

    // ======================= ÖĞRENCİ DETAYI =======================
    public async Task<IActionResult> Student(string id, int? course)
    {
        var student = (await LoadStudentsAsync(studentId: id)).FirstOrDefault();
        if (student is null) return NotFound();

        var today = Clock.Today;

        var topics = await _db.Topics
            .OrderBy(t => t.Course.Name).ThenBy(t => t.CourseId).ThenBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new { t.Id, t.Name, t.CourseId, CourseName = t.Course.Name, t.Course.ExamType, t.Course.GroupName })
            .ToListAsync();

        var stats = await _db.QuestionEntries.Where(q => q.StudentId == id)
            .GroupBy(q => q.TopicId)
            .Select(g => new
            {
                TopicId = g.Key,
                Solved = g.Sum(x => x.TotalQuestions),
                DetailedSolved = g.Sum(x => x.Correct != null ? x.TotalQuestions : 0),
                Correct = g.Sum(x => x.Correct ?? 0)
            })
            .ToDictionaryAsync(x => x.TopicId);
        var statuses = await _db.StudentTopicStatuses.Where(s => s.StudentId == id)
            .ToDictionaryAsync(s => s.TopicId);

        var coverage = await TeacherCoverage.ForStudentAsync(_db, Me, id);

        var model = new TeacherStudentDetailViewModel
        {
            StudentId = student.Id,
            FullName = student.FullName,
            UserName = student.UserName,
            IsActive = student.IsActive
        };

        var all = new List<StudentCourseGroup>();
        foreach (var g in topics.GroupBy(t => t.CourseId))
        {
            var group = new StudentCourseGroup
            {
                CourseId = g.Key, Label = g.First().CourseName, ExamType = g.First().ExamType, GroupName = g.First().GroupName,
                ReadOnly = !coverage.Covers(g.Key)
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
            all.Add(group);
        }

        all = all.OrderBy(c => CourseGrouping.SortKey(c.ExamType, c.GroupName, c.Label), CourseGrouping.Comparer).ToList();
        model.Courses = all.Where(c => !c.ReadOnly).ToList();      // sorumlu olunan dersler
        model.OtherCourseOptions = all.Where(c => c.ReadOnly)
            .Select(o => new CourseOption { Id = o.CourseId, Name = o.Label, ExamType = o.ExamType, GroupName = o.GroupName }).ToList();

        // Önce ders seçilir: varsayılan, öğretmenin kendi dersi (ilk sorumlu olduğu ders). Başka bir ders seçilirse
        // o dersin konuları gösterilir; sorumlu olunmayan ders salt okunur kalır.
        var chosen = (course is int cid ? all.FirstOrDefault(c => c.CourseId == cid) : null)
                     ?? model.Courses.FirstOrDefault() ?? all.FirstOrDefault();
        model.SelectedCourse = chosen;
        model.SelectedCourseId = chosen?.CourseId;
        model.AllCourseOptions = all.Select(o => new CourseOption { Id = o.CourseId, Name = o.Label, ExamType = o.ExamType, GroupName = o.GroupName, Mine = !o.ReadOnly }).ToList();

        model.PendingVerification = model.Courses.SelectMany(c => c.Topics)
            .Count(t => t.Status == TopicProgress.Completed && !t.Verified);

        model.Entries = await _db.QuestionEntries.Where(q => q.StudentId == id)
            .OrderByDescending(q => q.EntryDate).ThenByDescending(q => q.Id).Take(15)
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
                DurationMinutes = q.DurationMinutes,
                Source = q.Source,
                Note = q.Note,
                Difficulty = q.Difficulty,
                MistakeReason = q.MistakeReason,
                PageInfo = q.PageInfo
            }).ToListAsync();

        var last = await _db.QuestionEntries.Where(q => q.StudentId == id).MaxAsync(q => (DateOnly?)q.EntryDate);
        model.LastEntry = last;
        model.DaysSince = last.HasValue ? today.DayNumber - last.Value.DayNumber : null;
        model.WeekTotal = await _db.QuestionEntries
            .Where(q => q.StudentId == id && q.EntryDate >= today.AddDays(-6))
            .SumAsync(q => (int?)q.TotalQuestions) ?? 0;

        model.WeeklyGoal = await _db.Users.Where(u => u.Id == id)
            .Select(u => u.WeeklyQuestionGoal).FirstOrDefaultAsync();

        var examNets = await ExamQueries.NetsByStudentAsync(_db, new List<string> { id });
        if (examNets.TryGetValue(id, out var examList)) model.Exams = examList;

        return View(model);
    }

    // Öğretmen, gerektiğinde öğrencisinin konu durumunu günceller
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetTopicStatus(string studentId, int topicId, TopicProgress? status, string? returnUrl)
    {
        var student = (await LoadStudentsAsync(studentId: studentId)).FirstOrDefault();
        if (student is null) return NotFound();
        var access = await CheckTopicAccessAsync(studentId, topicId);
        if (access == TopicAccess.NotFound) return NotFound();
        if (access == TopicAccess.NotYourCourse) return NotYourCourse(returnUrl, studentId);

        if (status is null || !Enum.IsDefined(status.Value))
        {
            TempData["Error"] = "Bir durum seçmelisin.";
            return RedirectBack(returnUrl, studentId);
        }

        var s = await _db.StudentTopicStatuses.FirstOrDefaultAsync(x => x.StudentId == studentId && x.TopicId == topicId);
        if (s is null)
        {
            s = new StudentTopicStatus { StudentId = studentId, TopicId = topicId };
            _db.StudentTopicStatuses.Add(s);
        }
        // Öğretmen "tamamlandı" işaretlerse bu aynı zamanda onaydır; başka duruma alırsa onay kalkar.
        var newlyVerified = false;
        if (status.Value == TopicProgress.Completed)
        {
            if (!s.TeacherVerified || s.Status != TopicProgress.Completed)
            {
                s.TeacherVerified = true;
                s.VerifiedById = Me;
                s.VerifiedAt = DateTime.UtcNow;
                newlyVerified = true;
            }
        }
        else
        {
            s.TeacherVerified = false;
            s.VerifiedById = null;
            s.VerifiedAt = null;
        }
        s.Status = status.Value;
        await _db.SaveChangesAsync();
        if (newlyVerified) await NotifyTopicVerifiedAsync(studentId, topicId);

        TempData["Success"] = "Konu durumu güncellendi.";
        return RedirectBack(returnUrl, studentId);
    }

    // Öğrencinin "tamamlandı" dediği konuyu öğretmen onaylar
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyTopic(string studentId, int topicId, string? returnUrl)
    {
        var student = (await LoadStudentsAsync(studentId: studentId)).FirstOrDefault();
        if (student is null) return NotFound();
        var access = await CheckTopicAccessAsync(studentId, topicId);
        if (access == TopicAccess.NotFound) return NotFound();
        if (access == TopicAccess.NotYourCourse) return NotYourCourse(returnUrl, studentId);

        var s = await _db.StudentTopicStatuses.FirstOrDefaultAsync(x => x.StudentId == studentId && x.TopicId == topicId);
        if (s is null || s.Status != TopicProgress.Completed)
        {
            TempData["Error"] = "Yalnızca öğrencinin tamamlandı olarak işaretlediği konu onaylanabilir.";
            return RedirectBack(returnUrl, studentId);
        }

        s.TeacherVerified = true;
        s.VerifiedById = Me;
        s.VerifiedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await NotifyTopicVerifiedAsync(studentId, topicId);

        TempData["Success"] = "Konu onaylandı.";
        return RedirectBack(returnUrl, studentId);
    }

    // ======================= ÖĞRENCİ RAPORU (yazdırılabilir) =======================
    public async Task<IActionResult> StudentReport(string id)
    {
        var student = (await LoadStudentsAsync(studentId: id)).FirstOrDefault();
        if (student is null) return NotFound();

        var me = Me;
        var today = Clock.Today;
        var from7 = today.AddDays(-6);
        var from30 = today.AddDays(-29);

        var entries = await _db.QuestionEntries.Where(q => q.StudentId == id && q.EntryDate >= from30)
            .Select(q => new { q.EntryDate, q.TotalQuestions, q.Correct }).ToListAsync();
        var detailed = entries.Where(e => e.Correct.HasValue).ToList();
        var detailedTotal = detailed.Sum(e => e.TotalQuestions);

        var goals = await _db.Users.Where(u => u.Id == id)
            .Select(u => new { u.WeeklyQuestionGoal, u.TargetNet }).FirstAsync();
        var statuses = await _db.StudentTopicStatuses.Where(s => s.StudentId == id)
            .Select(s => new { s.Status, s.TeacherVerified }).ToListAsync();
        var nets = await ExamQueries.NetsByStudentAsync(_db, new List<string> { id });

        // Yalnızca bu öğretmenin verdiği ödevler
        var hw = await _db.HomeworkAssignments
            .Where(a => a.StudentId == id && a.Homework.TeacherId == me && !a.Homework.IsCancelled && !a.Homework.IsTemplate)
            .Select(a => new { a.Status, Late = a.Submission != null && a.Submission.IsLate })
            .ToListAsync();

        var model = new StudentReportViewModel
        {
            FullName = student.FullName,
            UserName = student.UserName,
            GeneratedAt = Clock.Now,
            Last7Total = entries.Where(e => e.EntryDate >= from7).Sum(e => e.TotalQuestions),
            Last30Total = entries.Sum(e => e.TotalQuestions),
            ActiveDays = entries.Select(e => e.EntryDate).Distinct().Count(),
            CorrectRate = detailedTotal > 0
                ? (int)Math.Round(detailed.Sum(e => e.Correct ?? 0) * 100.0 / detailedTotal) : null,
            WeeklyGoal = goals.WeeklyQuestionGoal,
            TargetNet = goals.TargetNet,
            TopicsTotal = await _db.Topics.CountAsync(),
            TopicsCompleted = statuses.Count(s => s.Status == TopicProgress.Completed),
            TopicsVerified = statuses.Count(s => s.Status == TopicProgress.Completed && s.TeacherVerified),
            TopicsInProgress = statuses.Count(s => s.Status == TopicProgress.InProgress),
            Exams = nets.TryGetValue(id, out var list) ? list.TakeLast(6).ToList() : new(),
            HomeworkTotal = hw.Count,
            HomeworkApproved = hw.Count(h => h.Status == HomeworkStatus.Approved),
            HomeworkOpen = hw.Count(h => h.Status is HomeworkStatus.Pending or HomeworkStatus.Redo or HomeworkStatus.Incomplete),
            HomeworkWaiting = hw.Count(h => h.Status is HomeworkStatus.Submitted or HomeworkStatus.Late),
            HomeworkLate = hw.Count(h => h.Late)
        };
        return View(model);
    }

    private async Task NotifyTopicVerifiedAsync(string studentId, int topicId)
    {
        var name = await _db.Topics.Where(t => t.Id == topicId).Select(t => t.Name).FirstOrDefaultAsync();
        if (name is null) return;

        _notify.Add(studentId, "Konu onaylandı: " + name, "Öğretmenin bu konuyu tamamladığını onayladı.",
            Url.Action("Topic", "Student", new { id = topicId }));
        await _db.SaveChangesAsync();
    }

    // ======================= GEÇİCİ ŞİFRE =======================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string studentId)
    {
        var student = (await LoadStudentsAsync(studentId: studentId)).FirstOrDefault();
        if (student is null) return NotFound();

        var user = await _userManager.FindByIdAsync(studentId);
        if (user is null) return NotFound();

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var password = PasswordGenerator.Generate();
        var result = await _userManager.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded)
        {
            TempData["Error"] = "Şifre sıfırlanamadı.";
            return RedirectToAction(nameof(Student), new { id = studentId });
        }

        user.MustChangePassword = true;
        await _userManager.UpdateAsync(user);
        await _userManager.SetLockoutEndDateAsync(user, null);
        await _userManager.ResetAccessFailedCountAsync(user);

        _db.AddAudit(Me, "PasswordReset", nameof(ApplicationUser), user.Id, $"{user.UserName} (öğretmen tarafından)");
        await _db.SaveChangesAsync();

        TempData["TempUser"] = user.UserName;
        TempData["TempPass"] = password;
        return RedirectToAction(nameof(Student), new { id = studentId });
    }

    // ======================= YARDIMCILAR =======================
    private enum TopicAccess { Allowed, NotFound, NotYourCourse }

    // Konu durumu değiştirme ve onay yalnızca öğretmenin bu öğrenci için eşleşmiş olduğu derslerde yapılabilir
    private async Task<TopicAccess> CheckTopicAccessAsync(string studentId, int topicId)
    {
        var courseId = await _db.Topics.Where(t => t.Id == topicId).Select(t => (int?)t.CourseId).FirstOrDefaultAsync();
        if (courseId is null) return TopicAccess.NotFound;

        var coverage = await TeacherCoverage.ForStudentAsync(_db, Me, studentId);
        return coverage.Covers(courseId.Value) ? TopicAccess.Allowed : TopicAccess.NotYourCourse;
    }

    private IActionResult NotYourCourse(string? returnUrl, string studentId)
    {
        TempData["Error"] = "Bu dersin öğretmeni olarak bu öğrenciyle eşleşmediğin için konu durumunu değiştiremez veya onaylayamazsın.";
        return RedirectBack(returnUrl, studentId);
    }

    private IActionResult RedirectBack(string? returnUrl, string studentId) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Student), new { id = studentId });

    // Yalnızca bu öğretmenle eşleşmiş öğrenciler
    private async Task<List<BaseStudent>> LoadStudentsAsync(string? search = null, string? studentId = null)
    {
        // Aynı öğrenci birden çok ders için eşleşmiş olabilir; öğrenci tek satır görünür
        var me = Me;
        var q = _db.Users.Where(u => _db.TeacherStudents.Any(p => p.TeacherId == me && p.StudentId == u.Id));

        if (!string.IsNullOrEmpty(studentId)) q = q.Where(u => u.Id == studentId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(u => u.FullName.Contains(s) || (u.UserName != null && u.UserName.Contains(s)));
        }

        var rows = await q.Select(u => new { u.Id, u.FullName, u.UserName, u.IsActive }).ToListAsync();
        return rows.Select(r => new BaseStudent(r.Id, r.FullName, r.UserName ?? "", r.IsActive))
                   .OrderBy(r => r.FullName).ToList();
    }

    private async Task<List<StudentRow>> BuildRowsAsync(List<BaseStudent> students)
    {
        var ids = students.Select(s => s.Id).ToList();
        var today = Clock.Today;
        var weekFrom = today.AddDays(-6);

        var lastDates = await _db.QuestionEntries.Where(q => ids.Contains(q.StudentId))
            .GroupBy(q => q.StudentId)
            .Select(g => new { g.Key, Last = g.Max(x => x.EntryDate) })
            .ToDictionaryAsync(x => x.Key, x => x.Last);

        var week = await _db.QuestionEntries.Where(q => ids.Contains(q.StudentId) && q.EntryDate >= weekFrom)
            .GroupBy(q => q.StudentId)
            .Select(g => new { g.Key, Total = g.Sum(x => x.TotalQuestions) })
            .ToDictionaryAsync(x => x.Key, x => x.Total);

        var homework = await _db.HomeworkAssignments
            .Where(a => ids.Contains(a.StudentId) && a.Status == HomeworkStatus.Pending
                        && !a.Homework.IsCancelled && a.Homework.TeacherId == Me)
            .GroupBy(a => a.StudentId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        // Onay bekleyen konular yalnızca öğretmenin sorumlu olduğu derslerden sayılır
        var coverage = await TeacherCoverage.ForStudentsAsync(_db, Me, ids);
        var pending = await _db.StudentTopicStatuses
            .Where(s => ids.Contains(s.StudentId) && s.Status == TopicProgress.Completed && !s.TeacherVerified)
            .Select(s => new { s.StudentId, s.Topic.CourseId })
            .ToListAsync();
        var verify = pending
            .Where(p => coverage.TryGetValue(p.StudentId, out var cv) && cv.Covers(p.CourseId))
            .GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => g.Count());

        var nets = await ExamQueries.NetsByStudentAsync(_db, ids);

        return students.Select(s =>
        {
            DateOnly? last = lastDates.TryGetValue(s.Id, out var l) ? l : null;
            nets.TryGetValue(s.Id, out var examList);
            var lastExam = examList is { Count: > 0 } ? examList[^1] : null;
            return new StudentRow
            {
                Id = s.Id,
                FullName = s.FullName,
                UserName = s.UserName,
                IsActive = s.IsActive,
                LastEntry = last,
                DaysSince = last.HasValue ? today.DayNumber - last.Value.DayNumber : null,
                WeekTotal = week.GetValueOrDefault(s.Id),
                PendingHomework = homework.GetValueOrDefault(s.Id),
                PendingVerification = verify.GetValueOrDefault(s.Id),
                LastExamNet = lastExam?.Net,
                LastExamChange = examList is { Count: > 1 } ? (decimal?)(examList[^1].Net - examList[^2].Net) : null
            };
        }).ToList();
    }
}
