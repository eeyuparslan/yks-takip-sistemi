using System.Security.Claims;
using CoreYKS.Infrastructure;
using CoreYKS.Models;
using DataAccessLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Controllers;

// Her giriş yapmış rol kendi bildirimlerini görür; başkasının bildirimine erişilemez.
[Authorize]
public class NotificationsController : Controller
{
    private const int ListLimit = 50;
    private const int KeepReadDays = 60;

    private readonly ApplicationDbContext _db;

    public NotificationsController(ApplicationDbContext db) => _db = db;

    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        var me = Me;

        // Okunmuş eski bildirimler temizlenir
        var cutoff = DateTime.UtcNow.AddDays(-KeepReadDays);
        await _db.Notifications.Where(n => n.UserId == me && n.IsRead && n.CreatedAt < cutoff).ExecuteDeleteAsync();

        var items = await _db.Notifications
            .Where(n => n.UserId == me)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(ListLimit)
            .Select(n => new NotificationRow
            {
                Id = n.Id,
                Title = n.Title,
                Message = n.Message,
                HasLink = n.LinkUrl != null,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            })
            .ToListAsync();

        foreach (var i in items) i.CreatedAt = Clock.FromUtc(i.CreatedAt);

        return View(new NotificationListViewModel
        {
            Items = items,
            Unread = await _db.Notifications.CountAsync(n => n.UserId == me && !n.IsRead)
        });
    }

    // Bildirimi okundu yapar ve bağlantısına götürür
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(int id)
    {
        var me = Me;
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == me);
        if (n is null) return NotFound();

        if (!n.IsRead)
        {
            n.IsRead = true;
            n.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return !string.IsNullOrEmpty(n.LinkUrl) && Url.IsLocalUrl(n.LinkUrl)
            ? LocalRedirect(n.LinkUrl)
            : RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        var me = Me;
        var now = DateTime.UtcNow;
        await _db.Notifications.Where(n => n.UserId == me && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, now));

        TempData["Success"] = "Tüm bildirimler okundu olarak işaretlendi.";
        return RedirectToAction(nameof(Index));
    }
}
