namespace BusinessLayer.Services;

public sealed record ExamTemplateSection(string Name, int Questions);

public sealed record ExamTemplate(string Type, ExamTemplateSection[] Sections);

/// <summary>
/// Sınav türüne göre deneme formunda otomatik gelen ders bölümleri (ÖSYM test yapısı).
/// Soru sayıları ÖSYM'nin güncel dağılımına göre başlangıç değeridir; yönetici formda düzenleyebilir.
/// </summary>
public static class ExamTemplates
{
    public static readonly ExamTemplate[] All =
    {
        new("TYT", new ExamTemplateSection[]
        {
            new("Türkçe", 40), new("Sosyal Bilimler", 20), new("Temel Matematik", 40), new("Fen Bilimleri", 20)
        }),
        new("AYT Sayısal", new ExamTemplateSection[]
        {
            new("Matematik", 40), new("Fizik", 14), new("Kimya", 13), new("Biyoloji", 13)
        }),
        new("AYT Eşit Ağırlık", new ExamTemplateSection[]
        {
            new("Türk Dili ve Edebiyatı", 24), new("Tarih-1", 10), new("Coğrafya-1", 6), new("Matematik", 40)
        }),
        new("AYT Sözel", new ExamTemplateSection[]
        {
            new("Türk Dili ve Edebiyatı", 24), new("Tarih-1", 10), new("Coğrafya-1", 6),
            new("Tarih-2", 11), new("Coğrafya-2", 11), new("Felsefe Grubu", 12), new("Din Kültürü", 6)
        }),
        new("YDT", new ExamTemplateSection[]
        {
            new("Yabancı Dil", 80)
        }),
    };

    public static ExamTemplate? Find(string? type) =>
        string.IsNullOrWhiteSpace(type)
            ? null
            : All.FirstOrDefault(t => string.Equals(t.Type, type.Trim(), StringComparison.OrdinalIgnoreCase));
}
