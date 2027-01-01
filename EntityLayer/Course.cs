namespace EntityLayer;

public class Course
{
    public int Id { get; set; }
    public string Name { get; set; } = "";   // TYT Fizik

    // Ders hiyerarşisi: sınav (TYT / AYT) → grup (Fen Bilimleri, Matematik, ...) → ders.
    // İkisi de boşsa ders "Diğer dersler" altında gösterilir.
    public string? ExamType { get; set; }     // "TYT" | "AYT"
    public string? GroupName { get; set; }    // "Fen Bilimleri"
}
