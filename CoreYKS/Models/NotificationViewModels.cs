namespace CoreYKS.Models;

public class NotificationRow
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Message { get; set; }
    public bool HasLink { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }   // Türkiye saatiyle
}

public class NotificationListViewModel
{
    public List<NotificationRow> Items { get; set; } = new();
    public int Unread { get; set; }
}

public class AnnouncementFormViewModel
{
    // Formdan gelenler
    public string? Title { get; set; }
    public string? Message { get; set; }
    public string? Audience { get; set; }                 // yönetici: students | teachers | everyone
    public List<string> StudentIds { get; set; } = new(); // öğretmen: seçilen öğrenciler

    // Ekran için
    public bool IsAdmin { get; set; }
    public List<HomeworkStudentOption> Students { get; set; } = new();
}
