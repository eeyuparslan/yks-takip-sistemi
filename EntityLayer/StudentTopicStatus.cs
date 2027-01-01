namespace EntityLayer;

// Öğrencinin konu durumu. Öğrencinin işareti, konuyu kesin öğrendiğinin kanıtı sayılmaz.
public class StudentTopicStatus
{
    public int Id { get; set; }

    public string StudentId { get; set; } = "";
    public ApplicationUser Student { get; set; } = null!;

    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public TopicProgress Status { get; set; } = TopicProgress.NotStarted;
    public DateTime? LastStudiedAt { get; set; }

    // Öğretmen doğrulaması: öğrenci "tamamlandı" der, öğretmen onaylar.
    // Durum "tamamlandı"dan çıkarsa onay otomatik kalkar.
    public bool TeacherVerified { get; set; }
    public string? VerifiedById { get; set; }
    public DateTime? VerifiedAt { get; set; }
}
