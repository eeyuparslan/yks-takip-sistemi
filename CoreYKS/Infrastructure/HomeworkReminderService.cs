using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Infrastructure;

// Arka planda belirli aralıkla çalışır ve öğrencilere ödev bildirimleri gönderir:
//   • teslim tarihine 24 saatten az kalan ödev için "Hatırlatma"
//   • son 48 saatte süresi geçmiş ödev için "Süresi geçti"
//   • öğretmene: son 48 saatte süresi geçmiş ve teslim etmeyen öğrencisi olan ödev için "Teslim edilmedi"
// Aynı ödev için aynı türde bildirim bir kez gönderilir (mevcut bildirimlere bakılarak),
// bu yüzden ek bir veritabanı sütunu gerekmez.
//
// Ayarlar (appsettings): Hatirlatma:Aktif (varsayılan true), Hatirlatma:KontrolDakika (varsayılan 30, 5-720)
public class HomeworkReminderService : BackgroundService
{
    internal const string ReminderPrefix = "Hatırlatma: ";
    internal const string OverduePrefix = "Süresi geçti: ";
    internal const string TeacherPrefix = "Teslim edilmedi: ";

    private static readonly HomeworkStatus[] Open =
        { HomeworkStatus.Pending, HomeworkStatus.Redo, HomeworkStatus.Incomplete };

    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly LinkGenerator _links;
    private readonly ILogger<HomeworkReminderService> _log;

    public HomeworkReminderService(IServiceScopeFactory scopes, IConfiguration config,
        LinkGenerator links, ILogger<HomeworkReminderService> log)
    {
        _scopes = scopes;
        _config = config;
        _links = links;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_config.GetValue("Hatirlatma:Aktif", true))
        {
            _log.LogInformation("Ödev hatırlatma servisi kapalı.");
            return;
        }

        var minutes = Math.Clamp(_config.GetValue("Hatirlatma:KontrolDakika", 30), 5, 720);

        // Uygulama (ve veritabanı) ayağa kalksın diye ilk çalışmadan önce kısa bekleme
        if (!await DelayAsync(TimeSpan.FromMinutes(1), ct)) return;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Bir tur başarısız olsa da servis çalışmaya devam eder
                _log.LogError(ex, "Ödev hatırlatma turu başarısız oldu.");
            }

            if (!await DelayAsync(TimeSpan.FromMinutes(minutes), ct)) break;
        }
    }

    private static async Task<bool> DelayAsync(TimeSpan span, CancellationToken ct)
    {
        try { await Task.Delay(span, ct); return true; }
        catch (OperationCanceledException) { return false; }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notify = scope.ServiceProvider.GetRequiredService<NotificationService>();

        var now = Clock.Now;   // teslim tarihleri Türkiye saatiyle saklanır
        var total = await RemindStudentsAsync(db, notify, now, ct)
                    + await NoticeTeachersAsync(db, notify, now, ct);

        if (total > 0)
        {
            await db.SaveChangesAsync(ct);
            _log.LogInformation("{Count} ödev bildirimi gönderildi.", total);
        }
    }

    private string Link(string action, string controller, int id) =>
        _links.GetPathByAction(action, controller, new { id }) ?? "";

    // Öğrencilere: yaklaşan teslim hatırlatması ve süresi geçti uyarısı. Eklenen bildirim sayısını döndürür.
    private async Task<int> RemindStudentsAsync(ApplicationDbContext db, NotificationService notify, DateTime now, CancellationToken ct)
    {
        var soon = now.AddHours(24);
        var overdueFrom = now.AddHours(-48);

        var candidates = await db.HomeworkAssignments
            .Where(a => Open.Contains(a.Status)
                        && !a.Homework.IsCancelled && !a.Homework.IsTemplate
                        && a.Student.IsActive
                        && a.Homework.DueDate > overdueFrom && a.Homework.DueDate <= soon)
            .Select(a => new { a.Id, a.StudentId, a.Homework.Title, a.Homework.DueDate })
            .ToListAsync(ct);
        if (candidates.Count == 0) return 0;

        var linkList = candidates.Select(c => Link("Submit", "StudentHomework", c.Id)).Where(l => l.Length > 0).ToList();
        var already = await db.Notifications
            .Where(n => linkList.Contains(n.LinkUrl!))
            .Select(n => new { n.UserId, n.LinkUrl, n.Title })
            .ToListAsync(ct);

        var sent = 0;
        foreach (var c in candidates)
        {
            var link = Link("Submit", "StudentHomework", c.Id);
            if (link.Length == 0) continue;

            var overdue = c.DueDate <= now;
            var prefix = overdue ? OverduePrefix : ReminderPrefix;

            if (already.Any(n => n.UserId == c.StudentId && n.LinkUrl == link
                                 && n.Title.StartsWith(prefix, StringComparison.Ordinal)))
                continue;

            if (overdue)
                notify.Add(c.StudentId, prefix + c.Title,
                    "Teslim tarihi geçti; yine de teslim edebilirsin (geç teslim olarak kaydedilir).", link);
            else
                notify.Add(c.StudentId, prefix + c.Title,
                    "Teslim: " + c.DueDate.ToString("d MMMM HH:mm", new System.Globalization.CultureInfo("tr-TR")), link);
            sent++;
        }

        return sent;
    }

    // Öğretmenlere: süresi geçmiş ödevde teslim etmeyen öğrenci sayısı (ödev başına bir kez)
    private async Task<int> NoticeTeachersAsync(ApplicationDbContext db, NotificationService notify, DateTime now, CancellationToken ct)
    {
        var overdueFrom = now.AddHours(-48);

        var groups = await db.HomeworkAssignments
            .Where(a => Open.Contains(a.Status)
                        && !a.Homework.IsCancelled && !a.Homework.IsTemplate
                        && a.Student.IsActive
                        && a.Homework.DueDate <= now && a.Homework.DueDate > overdueFrom)
            .GroupBy(a => new { a.HomeworkId, a.Homework.TeacherId, a.Homework.Title })
            .Select(g => new { g.Key.HomeworkId, g.Key.TeacherId, g.Key.Title, Count = g.Count() })
            .ToListAsync(ct);
        if (groups.Count == 0) return 0;

        var linkList = groups.Select(g => Link("Details", "TeacherHomework", g.HomeworkId)).Where(l => l.Length > 0).ToList();
        var already = await db.Notifications
            .Where(n => linkList.Contains(n.LinkUrl!))
            .Select(n => new { n.UserId, n.LinkUrl, n.Title })
            .ToListAsync(ct);

        var sent = 0;
        foreach (var g in groups)
        {
            var link = Link("Details", "TeacherHomework", g.HomeworkId);
            if (link.Length == 0) continue;
            if (already.Any(n => n.UserId == g.TeacherId && n.LinkUrl == link
                                 && n.Title.StartsWith(TeacherPrefix, StringComparison.Ordinal)))
                continue;

            notify.Add(g.TeacherId, TeacherPrefix + g.Title, g.Count + " öğrenci henüz teslim etmedi.", link);
            sent++;
        }
        return sent;
    }
}
