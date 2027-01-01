using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

// Yönetici: tüm öğrencilere / öğretmenlere / herkese duyuru.
// Öğretmen: kendi öğrencilerinden seçtiklerine kısa mesaj.
// Gönderilenler alıcıların bildirim kutusuna düşer.
[Authorize(Roles = Roles.Admin + "," + Roles.Teacher)]
public class AnnouncementsController : Controller
{
    private const int MaxTitle = 100;
    private const int MaxMessage = 250;

    private readonly ApplicationDbContext _db;
    private readonly NotificationService _notify;

    public AnnouncementsController(ApplicationDbContext db, NotificationService notify)
    {
        _db = db;
        _notify = notify;
    }

    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsAdmin => User.IsInRole(Roles.Admin);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = new AnnouncementFormViewModel { Audience = "students" };
        await FillAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(AnnouncementFormViewModel model)
    {
        var me = Me;
        var title = model.Title?.Trim();
        var message = model.Message?.Trim();

        if (string.IsNullOrEmpty(title)) ModelState.AddModelError("", "Başlık gerekli.");
        else if (title.Length > MaxTitle) ModelState.AddModelError("", $"Başlık en fazla {MaxTitle} karakter olabilir.");
        if (string.IsNullOrEmpty(message)) ModelState.AddModelError("", "Mesaj gerekli.");
        else if (message.Length > MaxMessage) ModelState.AddModelError("", $"Mesaj en fazla {MaxMessage} karakter olabilir.");

        List<string> recipients = new();
        string prefix;

        if (IsAdmin)
        {
            prefix = "Duyuru: ";
            switch (model.Audience)
            {
                case "students": recipients = await ActiveIdsAsync(Roles.Student); break;
                case "teachers": recipients = await ActiveIdsAsync(Roles.Teacher); break;
                case "everyone":
                    recipients = (await ActiveIdsAsync(Roles.Student)).Concat(await ActiveIdsAsync(Roles.Teacher)).Distinct().ToList();
                    break;
                default: ModelState.AddModelError("", "Alıcı grubunu seç."); break;
            }
        }
        else
        {
            prefix = "Mesaj: ";
            var allowed = (await AllowedStudentsAsync()).Select(s => s.Id).ToHashSet();
            var chosen = model.StudentIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
            if (chosen.Count == 0) ModelState.AddModelError("", "En az bir öğrenci seç.");
            else if (chosen.Any(id => !allowed.Contains(id))) ModelState.AddModelError("", "Seçilen öğrencilerden biri sana atanmış değil.");
            else recipients = chosen;
        }

        recipients = recipients.Where(id => id != me).ToList();
        if (ModelState.IsValid && recipients.Count == 0)
            ModelState.AddModelError("", "Gönderilecek aktif kullanıcı bulunamadı.");

        if (!ModelState.IsValid)
        {
            await FillAsync(model);
            return View("Index", model);
        }

        var sender = await _db.Users.Where(u => u.Id == me).Select(u => u.FullName).FirstAsync();
        foreach (var id in recipients)
            _notify.Add(id, prefix + title, message + " — " + sender);

        if (IsAdmin)
            _db.AddAudit(me, "AnnouncementSent", nameof(Notification), null, $"{recipients.Count} alıcı | {title}");

        await _db.SaveChangesAsync();

        TempData["Success"] = $"{recipients.Count} kişiye gönderildi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- yardımcılar ----------------
    private async Task<List<string>> ActiveIdsAsync(string role) =>
        await (from ur in _db.UserRoles
               join r in _db.Roles on ur.RoleId equals r.Id
               join u in _db.Users on ur.UserId equals u.Id
               where r.Name == role && u.IsActive
               select u.Id).ToListAsync();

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

    private async Task FillAsync(AnnouncementFormViewModel model)
    {
        model.IsAdmin = IsAdmin;
        model.Students = IsAdmin ? new() : await AllowedStudentsAsync();
    }
}
