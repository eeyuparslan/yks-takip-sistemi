using System.Text;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

// Yönetici: kurum geneli raporlar, CSV dışa aktarma ve denetim kaydı
[Authorize(Roles = Roles.Admin)]
public class ReportsController : Controller
{
    private const int AuditPageSize = 30;

    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;

    public ReportsController(ApplicationDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    private int InactiveDays => _config.GetValue("Ogretmen:GirisYokGun", 3);

    // Belirli roldeki aktif kullanıcılar
    private IQueryable<ApplicationUser> ActiveInRole(string role) =>
        from ur in _db.UserRoles
        join r in _db.Roles on ur.RoleId equals r.Id
        join u in _db.Users on ur.UserId equals u.Id
        where r.Name == role && u.IsActive
        select u;

    // ======================= ÖZET RAPOR =======================
    public async Task<IActionResult> Index()
    {
        var today = Clock.Today;
        var now = Clock.Now;
        var from7 = today.AddDays(-6);
        var from30 = today.AddDays(-29);
        var limit = today.AddDays(-InactiveDays);

        var students = await ActiveInRole(Roles.Student).Select(u => u.Id).ToListAsync();
        var teachers = await ActiveInRole(Roles.Teacher).Select(u => new { u.Id, u.FullName }).ToListAsync();
        var studentSet = students.ToHashSet();

        // Öğrenci başına son giriş ve son 7 gün toplamı
        var lastEntry = await _db.QuestionEntries.GroupBy(q => q.StudentId)
            .Select(g => new { g.Key, Last = g.Max(x => x.EntryDate) })
            .ToDictionaryAsync(x => x.Key, x => x.Last);
        var last7 = await _db.QuestionEntries.Where(q => q.EntryDate >= from7)
            .GroupBy(q => q.StudentId)
            .Select(g => new { g.Key, Total = g.Sum(x => x.TotalQuestions) })
            .ToDictionaryAsync(x => x.Key, x => x.Total);

        bool IsInactive(string id) => !lastEntry.TryGetValue(id, out var d) || d < limit;

        var model = new ReportsIndexViewModel
        {
            ActiveStudents = students.Count,
            ActiveTeachers = teachers.Count,
            InactiveDays = InactiveDays,
            Last7Questions = last7.Where(x => studentSet.Contains(x.Key)).Sum(x => x.Value),
            Last30Questions = await _db.QuestionEntries.Where(q => q.EntryDate >= from30)
                .SumAsync(q => (int?)q.TotalQuestions) ?? 0,
            InactiveStudents = students.Count(IsInactive),
            ExamCount = await _db.Exams.CountAsync()
        };

        // Ödev teslim oranı: süresi gelmiş atamalar içinde teslim edilmiş (ve sonrası) olanlar
        var due = _db.HomeworkAssignments.Where(a => !a.Homework.IsCancelled && !a.Homework.IsTemplate
                                                     && a.Homework.DueDate <= now);
        model.HomeworkDue = await due.CountAsync();
        model.HomeworkDone = await due.CountAsync(a => a.Status != HomeworkStatus.Pending
                                                       && a.Status != HomeworkStatus.Redo
                                                       && a.Status != HomeworkStatus.Incomplete);

        // Öğretmen tablosu
        var pairs = await _db.TeacherStudents.Select(p => new { p.TeacherId, p.StudentId }).ToListAsync();
        model.UnpairedStudents = students.Count(id => pairs.All(p => p.StudentId != id));

        var pendingReview = await _db.HomeworkAssignments
            .Where(a => (a.Status == HomeworkStatus.Submitted || a.Status == HomeworkStatus.Late) && !a.Homework.IsCancelled)
            .GroupBy(a => a.Homework.TeacherId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        var pendingVerify = await _db.StudentTopicStatuses
            .Where(s => s.Status == TopicProgress.Completed && !s.TeacherVerified)
            .GroupBy(s => s.StudentId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        foreach (var t in teachers.OrderBy(t => t.FullName))
        {
            var mine = pairs.Where(p => p.TeacherId == t.Id && studentSet.Contains(p.StudentId))
                            .Select(p => p.StudentId).Distinct().ToList();
            model.Teachers.Add(new TeacherReportRow
            {
                TeacherName = t.FullName,
                Students = mine.Count,
                Last7Questions = mine.Sum(id => last7.GetValueOrDefault(id)),
                Inactive = mine.Count(IsInactive),
                PendingReview = pendingReview.GetValueOrDefault(t.Id),
                PendingVerification = mine.Sum(id => pendingVerify.GetValueOrDefault(id))
            });
        }

        return View(model);
    }

    // ======================= CSV DIŞA AKTARMA =======================
    public async Task<IActionResult> ExportStudents()
    {
        var today = Clock.Today;
        var from7 = today.AddDays(-6);
        var from30 = today.AddDays(-29);

        var students = await ActiveInRole(Roles.Student)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.UserName, u.WeeklyQuestionGoal, u.TargetNet })
            .ToListAsync();
        var ids = students.Select(s => s.Id).ToList();

        var entries = await _db.QuestionEntries.Where(q => ids.Contains(q.StudentId))
            .Select(q => new { q.StudentId, q.EntryDate, q.TotalQuestions }).ToListAsync();
        var statuses = await _db.StudentTopicStatuses
            .Where(s => ids.Contains(s.StudentId) && s.Status == TopicProgress.Completed)
            .Select(s => new { s.StudentId, s.TeacherVerified }).ToListAsync();
        var teacherNames = await (from p in _db.TeacherStudents
                                  join u in _db.Users on p.TeacherId equals u.Id
                                  select new { p.StudentId, u.FullName }).ToListAsync();
        var nets = await ExamQueries.NetsByStudentAsync(_db, ids);

        var sb = new StringBuilder();
        sb.AppendLine("Ad soyad;Kullanıcı adı;Öğretmen;Son giriş;Son 7 gün soru;Son 30 gün soru;Tamamlanan konu;Onaylı konu;Son deneme neti;Haftalık hedef;Net hedefi");
        foreach (var s in students)
        {
            var mine = entries.Where(e => e.StudentId == s.Id).ToList();
            var last = mine.Count == 0 ? (DateOnly?)null : mine.Max(e => e.EntryDate);
            var done = statuses.Where(x => x.StudentId == s.Id).ToList();
            var lastNet = nets.TryGetValue(s.Id, out var list) && list.Count > 0 ? list[^1].Net.ToString("0.00") : "";
            var teachersText = string.Join(", ", teacherNames.Where(t => t.StudentId == s.Id).Select(t => t.FullName).Distinct());

            sb.AppendLine(string.Join(';', new[]
            {
                Csv(s.FullName), Csv(s.UserName), Csv(teachersText),
                last?.ToString("dd.MM.yyyy") ?? "",
                mine.Where(e => e.EntryDate >= from7).Sum(e => e.TotalQuestions).ToString(),
                mine.Where(e => e.EntryDate >= from30).Sum(e => e.TotalQuestions).ToString(),
                done.Count.ToString(), done.Count(x => x.TeacherVerified).ToString(),
                lastNet, s.WeeklyQuestionGoal?.ToString() ?? "", s.TargetNet?.ToString("0.##") ?? ""
            }));
        }

        // Excel'in Türkçe karakterleri doğru açması için BOM eklenir
        var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"ogrenci-raporu-{today:yyyyMMdd}.csv");
    }

    // Excel'de formül olarak çalışabilecek hücreleri etkisizleştirir ve ayırıcıları korur
    private static string Csv(string? value)
    {
        value ??= "";
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n'))
            value = "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    // ======================= DENETİM KAYDI =======================
    public async Task<IActionResult> Audit(string? filter, int page = 1)
    {
        var q = _db.AuditLogs.AsQueryable();
        if (!string.IsNullOrWhiteSpace(filter)) q = q.Where(l => l.Action == filter);

        var total = await q.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)AuditPageSize));
        page = Math.Clamp(page, 1, pages);

        var logs = await q.OrderByDescending(l => l.At).ThenByDescending(l => l.Id)
            .Skip((page - 1) * AuditPageSize).Take(AuditPageSize).ToListAsync();

        var userIds = logs.Where(l => l.UserId != null).Select(l => l.UserId!).Distinct().ToList();
        var names = await _db.Users.Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName }).ToDictionaryAsync(x => x.Id, x => x.FullName);

        var codes = await _db.AuditLogs.Select(l => l.Action).Distinct().ToListAsync();

        return View(new AuditViewModel
        {
            Action = filter,
            Page = page,
            TotalPages = pages,
            Actions = codes.Select(c => (c, AuditText.Describe(c))).OrderBy(x => x.Item2).ToList(),
            Rows = logs.Select(l => new AuditRow
            {
                At = Clock.FromUtc(l.At),
                ActionText = AuditText.Describe(l.Action),
                UserName = l.UserId != null && names.TryGetValue(l.UserId, out var n) ? n : "Sistem",
                EntityName = l.EntityName,
                Details = l.Details
            }).ToList()
        });
    }
}
