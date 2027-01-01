namespace EntityLayer;

public class QuestionEntry
{
    public int Id { get; set; }

    public string StudentId { get; set; } = "";
    public ApplicationUser Student { get; set; } = null!;

    public int TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public DateOnly EntryDate { get; set; }
    public int TotalQuestions { get; set; }

    // İsteğe bağlı ayrıntı: ya üçü birden boş (girilmedi) ya da üçü dolu ve toplamı soru sayısına eşit
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }

    public int? DurationMinutes { get; set; }
    public string? Source { get; set; }
    public string? Note { get; set; }

    // Koçluk uygulamalarında yaygın ek alanlar
    public int? Difficulty { get; set; }          // 1 Kolay, 2 Orta, 3 Zor (öğrencinin algısı)
    public string? MistakeReason { get; set; }    // yanlışların ana nedeni (Labels.MistakeReasons)
    public string? PageInfo { get; set; }         // sayfa / test numarası

    // Ödevden otomatik oluşturulduysa hangi ödev atamasından geldiği (öğrencinin kendi girişlerinde null)
    public int? HomeworkAssignmentId { get; set; }

    public bool IsDeleted { get; set; }          // yumuşak silme
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
