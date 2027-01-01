namespace CoreYKS.Models;

public class StudentRow
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; }
    public DateOnly? LastEntry { get; set; }
    public int? DaysSince { get; set; }          // null = hiç giriş yok
    public int WeekTotal { get; set; }
    public int PendingHomework { get; set; }
    public int PendingVerification { get; set; }   // tamamlandı dediği halde onay bekleyen konu
    public decimal? LastExamNet { get; set; }
    public decimal? LastExamChange { get; set; }
}

public class TeacherHomeViewModel
{
    public int StudentCount { get; set; }
    public int InactiveDays { get; set; }
    public int InactiveCount { get; set; }
    public List<StudentRow> Attention { get; set; } = new();
}

public class TeacherStudentsViewModel
{
    public List<StudentRow> Items { get; set; } = new();
    public string? Search { get; set; }
    public int? InactiveDays { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; }
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }
    public bool Filtered => !string.IsNullOrWhiteSpace(Search) || InactiveDays.HasValue;
}

public class CourseOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? ExamType { get; set; }
    public string? GroupName { get; set; }
    public bool Mine { get; set; }     // öğretmen bu dersten sorumlu
}

public class TeacherStudentDetailViewModel
{
    public string StudentId { get; set; } = "";
    public string FullName { get; set; } = "";
    public string UserName { get; set; } = "";
    public bool IsActive { get; set; }
    public DateOnly? LastEntry { get; set; }
    public int? DaysSince { get; set; }
    public int WeekTotal { get; set; }
    public int? WeeklyGoal { get; set; }
    public int PendingVerification { get; set; }   // tamamlandı dediği halde onay bekleyen konu sayısı
    // Öğretmenin bu öğrenci için sorumlu olduğu dersler (durum değiştirilebilir, onaylanabilir)
    public List<StudentCourseGroup> Courses { get; set; } = new();
    // Sorumlu olmadığı dersler: yalnızca seçip görüntüleyebilir
    public List<CourseOption> OtherCourseOptions { get; set; } = new();
    // Ders seçici: tüm dersler (sorumlu olunanlar işaretli) ve seçili dersin konuları
    public List<CourseOption> AllCourseOptions { get; set; } = new();
    public StudentCourseGroup? SelectedCourse { get; set; }
    public int? SelectedCourseId { get; set; }
    public List<EntryRow> Entries { get; set; } = new();
    public List<ExamNetPoint> Exams { get; set; } = new();   // eskiden yeniye
}
