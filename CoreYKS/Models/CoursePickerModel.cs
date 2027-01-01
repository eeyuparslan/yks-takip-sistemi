namespace CoreYKS.Models;

public class CoursePickerItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? ExamType { get; set; }
    public string? GroupName { get; set; }
    public string? Hint { get; set; }       // listede dersin yanında görünen kısa not (ör. "5/12")
    public bool Pinned { get; set; }        // listenin en üstünde ayrı grupta gösterilir (ör. öğretmenin kendi dersleri)
}

// Ders seçimi için ortak açılır liste: önce ders seçilir, sonra sayfa o dersin konularını gösterir.
public class CoursePickerModel
{
    public string Action { get; set; } = "";
    public string Controller { get; set; } = "";
    public string ParamName { get; set; } = "course";
    public Dictionary<string, string?> RouteValues { get; set; } = new();   // ör. öğrenci id
    public List<CoursePickerItem> Items { get; set; } = new();
    public int? SelectedId { get; set; }
    public string Label { get; set; } = "Ders";
    public string PinnedLabel { get; set; } = "Derslerim";
}
