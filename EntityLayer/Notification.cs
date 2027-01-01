namespace EntityLayer;

// Uygulama içi bildirim. Yalnızca alıcı kullanıcı görür.
public class Notification
{
    public int Id { get; set; }

    public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;

    public string Title { get; set; } = "";
    public string? Message { get; set; }
    public string? LinkUrl { get; set; }       // yalnızca uygulama içi (yerel) adres

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}
