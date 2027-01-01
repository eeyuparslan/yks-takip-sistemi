using System.Globalization;

namespace BusinessLayer.Services;

/// <summary>
/// Derslerin sınav → grup → ders hiyerarşisi (örn. TYT → Fen Bilimleri → Fizik, Kimya, Biyoloji).
/// Ders seçilen her ekranda dersler bu sırayla, grup başlıklarıyla listelenir.
/// </summary>
public static class CourseGrouping
{
    public const string OtherLabel = "Diğer dersler";

    public static readonly string[] ExamTypes = { "TYT", "AYT" };
    public static readonly string[] Groups = { "Türkçe", "Matematik", "Fen Bilimleri", "Sosyal Bilimler", "Yabancı Dil" };

    // Bilinen YKS dersleri, gösterim sırasıyla (grup içindeki sıra buradaki sıradır)
    private static readonly (string Name, string Exam, string Group)[] Known =
    {
        ("TYT Türkçe",        "TYT", "Türkçe"),
        ("TYT Matematik",     "TYT", "Matematik"),
        ("TYT Geometri",      "TYT", "Matematik"),
        ("TYT Fizik",         "TYT", "Fen Bilimleri"),
        ("TYT Kimya",         "TYT", "Fen Bilimleri"),
        ("TYT Biyoloji",      "TYT", "Fen Bilimleri"),
        ("TYT Tarih",         "TYT", "Sosyal Bilimler"),
        ("TYT Coğrafya",      "TYT", "Sosyal Bilimler"),
        ("TYT Felsefe",       "TYT", "Sosyal Bilimler"),
        ("AYT Matematik",     "AYT", "Matematik"),
        ("AYT Geometri",      "AYT", "Matematik"),
        ("AYT Fizik",         "AYT", "Fen Bilimleri"),
        ("AYT Kimya",         "AYT", "Fen Bilimleri"),
        ("AYT Biyoloji",      "AYT", "Fen Bilimleri"),
        ("AYT Edebiyat",      "AYT", "Sosyal Bilimler"),
        ("AYT Tarih",         "AYT", "Sosyal Bilimler"),
        ("AYT Coğrafya",      "AYT", "Sosyal Bilimler"),
        ("AYT Felsefe Grubu", "AYT", "Sosyal Bilimler"),
    };

    public static IEnumerable<string> KnownCourseNames => Known.Select(k => k.Name);

    public static readonly StringComparer Comparer = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: false);

    /// <summary>Bilinen bir YKS dersinin sınavını ve grubunu döndürür; bilinmiyorsa null.</summary>
    public static (string Exam, string Group)? Lookup(string? courseName)
    {
        if (string.IsNullOrWhiteSpace(courseName)) return null;
        var hit = Known.FirstOrDefault(k => string.Equals(k.Name, courseName.Trim(), StringComparison.OrdinalIgnoreCase));
        return hit.Name is null ? null : (hit.Exam, hit.Group);
    }

    /// <summary>"TYT Fizik" → "Fizik" (sınav adı başlıkta zaten göründüğünde tekrar edilmez).</summary>
    public static string ShortName(string name, string? examType)
    {
        var e = Clean(examType);
        if (e is not null && name.Length > e.Length + 1 && name.StartsWith(e + " ", StringComparison.OrdinalIgnoreCase))
            return name[(e.Length + 1)..].Trim();
        return name;
    }

    /// <summary>Grup başlığı: "TYT · Fen Bilimleri"; ikisi de boşsa "Diğer dersler".</summary>
    public static string GroupLabel(string? examType, string? group)
    {
        var e = Clean(examType);
        var g = Clean(group);
        if (e is null && g is null) return OtherLabel;
        if (g is null) return e!;
        if (e is null) return g;
        return $"{e} · {g}";
    }

    /// <summary>Sıralama anahtarı: sınav, grup, bilinen ders sırası, ad. <see cref="Comparer"/> ile karşılaştırılır.</summary>
    public static string SortKey(string? examType, string? group, string name)
    {
        var e = Clean(examType);
        var g = Clean(group);

        var examRank = e is null ? 99 : Index(ExamTypes, e);
        var groupRank = g is null ? 99 : Index(Groups, g);
        var known = Array.FindIndex(Known, k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase));
        var courseRank = known < 0 ? 999 : known;

        return $"{examRank:00}|{groupRank:00}|{g}|{courseRank:000}|{name}";
    }

    public sealed class Block<T>
    {
        public string Label { get; init; } = "";
        public List<T> Items { get; } = new();
    }

    /// <summary>Dersleri hiyerarşik sırayla dizip aynı grup başlığı altında ardışık bloklara böler.</summary>
    public static List<Block<T>> Group<T>(IEnumerable<T> items, Func<T, string?> examType, Func<T, string?> group, Func<T, string> name)
    {
        var blocks = new List<Block<T>>();
        foreach (var item in items.OrderBy(i => SortKey(examType(i), group(i), name(i)), Comparer))
        {
            var label = GroupLabel(examType(item), group(item));
            if (blocks.Count == 0 || blocks[^1].Label != label)
                blocks.Add(new Block<T> { Label = label });
            blocks[^1].Items.Add(item);
        }
        return blocks;
    }

    private static int Index(string[] list, string value)
    {
        var i = Array.FindIndex(list, x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase));
        return i < 0 ? list.Length : i;     // bilinmeyen değerler bilinenlerden sonra
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
