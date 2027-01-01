namespace EntityLayer;

// Yönetici tarafından tanımlanan deneme. Net hesabı bu denemenin katsayılarıyla yapılır;
// katsayılar varsayılmaz, yönetici her deneme için açıkça girer.
public class Exam
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly ExamDate { get; set; }
    public string ExamType { get; set; } = "";          // TYT, AYT Sayısal vb. (serbest metin)
    public decimal CorrectCoefficient { get; set; }
    public decimal WrongCoefficient { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<ExamSection> Sections { get; set; } = new();
}
