using System.ComponentModel.DataAnnotations;

namespace CoreYKS.Models;

public class CourseTab
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? ExamType { get; set; }
    public string? GroupName { get; set; }
    public int TopicCount { get; set; }
}

public class TopicRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}

public class CurriculumViewModel
{
    public List<CourseTab> Courses { get; set; } = new();
    public int? SelectedCourseId { get; set; }
    public string SelectedCourseName { get; set; } = "";
    public List<TopicRow> Topics { get; set; } = new();
    public int TopicCount { get; set; }
    public string? Search { get; set; }
}

public class TopicFormViewModel
{
    public int? Id { get; set; }
    public int CourseId { get; set; }
    public string? CourseName { get; set; }

    [Required(ErrorMessage = "Konu adı gerekli.")]
    [StringLength(200, ErrorMessage = "Konu adı en fazla 200 karakter olabilir.")]
    [Display(Name = "Konu adı")]
    public string Name { get; set; } = "";

    [Range(0, 9999, ErrorMessage = "Sıra 0 ile 9999 arasında olmalı.")]
    [Display(Name = "Sıra")]
    public int SortOrder { get; set; }
}
