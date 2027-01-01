using EntityLayer;

namespace BusinessLayer.Services;

// Ekranda görünen Türkçe etiketler. Renk tek başına anlam taşımaz: her etiketin ikonu ve yazısı var.
public static class Labels
{
    public static string Progress(TopicProgress p) => p switch
    {
        TopicProgress.NotStarted => "Başlanmadı",
        TopicProgress.InProgress => "Çalışılıyor",
        TopicProgress.Completed => "Tamamlandı",
        _ => p.ToString()
    };

    public static string ProgressIcon(TopicProgress p) => p switch
    {
        TopicProgress.NotStarted => "radio_button_unchecked",
        TopicProgress.InProgress => "edit_note",
        TopicProgress.Completed => "task_alt",
        _ => "help"
    };

    // Son girişten bu yana geçen gün sayısına göre etiket (renk + ikon + yazı)
    public static (string Text, string Icon, string Css) Inactivity(int? days) => days switch
    {
        null => ("Hiç giriş yok", "error", "bg-red-100 text-red-800"),
        >= 7 => ($"{days} gündür giriş yok", "error", "bg-red-100 text-red-800"),
        >= 3 => ($"{days} gündür giriş yok", "warning", "bg-amber-100 text-amber-900"),
        0 => ("Bugün giriş yaptı", "check_circle", "bg-green-100 text-green-800"),
        1 => ("Dün giriş yaptı", "check_circle", "bg-green-100 text-green-800"),
        _ => ($"{days} gün önce", "check_circle", "bg-green-100 text-green-800")
    };

    // Deneme katılım durumu (renk + ikon + yazı)
    public static (string Text, string Icon, string Css) Attendance(AttendanceStatus a) => a switch
    {
        AttendanceStatus.Attended => ("Katıldı", "check_circle", "bg-green-100 text-green-800"),
        AttendanceStatus.NotAttended => ("Katılmadı", "cancel", "bg-red-100 text-red-800"),
        AttendanceStatus.Excused => ("İzinli", "event_busy", "bg-amber-100 text-amber-900"),
        _ => ("Belirsiz", "help", "bg-surface-container text-on-surface-variant")
    };

    // Soru girişi: zorluk (1-3) ve yanlış nedeni listesi
    public static string? Difficulty(int? d) => d switch { 1 => "Kolay", 2 => "Orta", 3 => "Zor", _ => null };

    public static readonly string[] MistakeReasons =
    {
        "Bilgi eksiği",
        "İşlem / dikkat hatası",
        "Soruyu yanlış okudum",
        "Süre yetmedi",
        "Tahmin ettim"
    };
}
