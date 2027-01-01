using DataAccessLayer;
using EntityLayer;

namespace BusinessLayer.Services;

// Bildirimi bağlama ekler; kaydetme (SaveChanges) çağıran tarafın işidir.
public class NotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db) => _db = db;

    public void Add(string userId, string title, string? message = null, string? linkUrl = null)
    {
        // Yalnızca uygulama içi adreslere izin verilir ("/" ile başlayan, "//" ile başlamayan)
        if (linkUrl is not null && !(linkUrl.StartsWith('/') && !linkUrl.StartsWith("//")))
            linkUrl = null;

        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = Cut(title, 150)!,
            Message = Cut(message, 300),
            LinkUrl = Cut(linkUrl, 300)
        });
    }

    private static string? Cut(string? s, int max)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim();
        return s.Length > max ? s[..max] : s;
    }
}
