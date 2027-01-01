namespace EntityLayer;

// Öğrencinin bir denemedeki bir ders bölümü için doğru / yanlış / boş sayıları.
// Net saklanmaz; denemenin katsayılarıyla hesaplanır.
public class ExamResult
{
    public int Id { get; set; }

    public int ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public int ExamSectionId { get; set; }
    public ExamSection ExamSection { get; set; } = null!;

    public string StudentId { get; set; } = "";
    public ApplicationUser Student { get; set; } = null!;

    public int Correct { get; set; }
    public int Wrong { get; set; }
    public int Blank { get; set; }

    public DateTime EnteredAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
