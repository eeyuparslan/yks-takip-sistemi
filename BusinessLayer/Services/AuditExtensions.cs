using DataAccessLayer;
using EntityLayer;

namespace BusinessLayer.Services;

public static class AuditExtensions
{
    // Kaydı bağlama ekler; SaveChanges çağıran tarafta yapılır.
    public static void AddAudit(this ApplicationDbContext db, string? userId, string action,
                                string entityName, string? entityId, string? details)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details
        });
    }
}

// İşlem kodlarının ekranda görünen Türkçe karşılıkları
public static class AuditText
{
    public static string Describe(string code) => code switch
    {
        "UserCreated" => "Kullanıcı oluşturuldu",
        "RoleChanged" => "Rol değiştirildi",
        "UserActivated" => "Kullanıcı aktifleştirildi",
        "UserDeactivated" => "Kullanıcı pasife alındı",
        "PasswordReset" => "Şifre sıfırlandı",
        "PairingCreated" => "Öğretmen–öğrenci eşleştirmesi eklendi",
        "PairingDeleted" => "Eşleştirme kaldırıldı",
        "CourseCreated" => "Ders eklendi",
        "CourseUpdated" => "Ders düzenlendi",
        "CourseDeleted" => "Ders silindi",
        "TopicCreated" => "Konu eklendi",
        "TopicUpdated" => "Konu düzenlendi",
        "TopicDeleted" => "Konu silindi",
        "ExamCreated" => "Deneme tanımlandı",
        "ExamUpdated" => "Deneme düzenlendi",
        "ExamDeleted" => "Deneme silindi",
        "ExamAttendanceSaved" => "Deneme katılım durumları kaydedildi",
        "UsersImported" => "Toplu öğrenci aktarma yapıldı",
        "CurriculumSeeded" => "Hazır konu listesi yüklendi",
        "AnnouncementSent" => "Duyuru gönderildi",
        _ => code
    };
}
