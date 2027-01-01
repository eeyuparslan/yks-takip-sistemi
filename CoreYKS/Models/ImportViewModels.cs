namespace CoreYKS.Models;

public class ImportRow
{
    public int Line { get; set; }
    public string? FullName { get; set; }
    public string? UserName { get; set; }
    public string? TeacherName { get; set; }
    public string Status { get; set; } = "";    // Oluşturuldu / Atlandı / Hata
    public string? Message { get; set; }
    public string? Password { get; set; }       // yalnızca bu sonuç sayfasında gösterilir, saklanmaz
}

public class ImportResultViewModel
{
    public List<ImportRow> Rows { get; set; } = new();
    public int Created => Rows.Count(r => r.Status == "Oluşturuldu");
    public int Skipped => Rows.Count(r => r.Status == "Atlandı");
    public int Failed => Rows.Count(r => r.Status == "Hata");
}
