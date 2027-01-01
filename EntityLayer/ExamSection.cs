namespace EntityLayer;

// Denemenin ders bölümü (Türkçe, Matematik...). Sonuçlar ders bazında girilir.
public class ExamSection
{
    public int Id { get; set; }

    public int ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public string Name { get; set; } = "";
    public int? QuestionCount { get; set; }
    public int SortOrder { get; set; }
}
