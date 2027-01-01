using System.ComponentModel.DataAnnotations;

namespace CoreYKS.Models;

public class CourseRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? ExamType { get; set; }
    public string? GroupName { get; set; }
    public int TopicCount { get; set; }
}

public class CourseListViewModel
{
    public List<CourseRow> Items { get; set; } = new();
}

public class CourseFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Ders adı gerekli.")]
    [StringLength(100, ErrorMessage = "Ders adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Ders adı")]
    public string Name { get; set; } = "";

    [Display(Name = "Sınav")]
    public string? ExamType { get; set; }

    [Display(Name = "Grup")]
    public string? GroupName { get; set; }
}
