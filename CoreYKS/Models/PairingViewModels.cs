using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoreYKS.Models;

public class PairStudentRow
{
    public int PairId { get; set; }
    public string StudentId { get; set; } = "";
    public string StudentName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int? CourseId { get; set; }
    public string CourseName { get; set; } = "Tüm dersler";   // CourseId boşsa öğretmen tüm derslerden sorumludur
}

public class TeacherPairGroup
{
    public string TeacherId { get; set; } = "";
    public string TeacherName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<PairStudentRow> Students { get; set; } = new();
    // Aynı öğrenci birden çok ders için eşleşmiş olabilir; öğrenci sayısı tekrarsız hesaplanır
    public int StudentCount => Students.Select(s => s.StudentId).Distinct().Count();
}

public class UnassignedStudent
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public class PairingListViewModel
{
    public List<TeacherPairGroup> Groups { get; set; } = new();
    public List<UnassignedStudent> Unassigned { get; set; } = new();
    public string? TeacherId { get; set; }
    public List<SelectListItem> TeacherOptions { get; set; } = new();
    public int TeacherCount { get; set; }
    public int StudentCount { get; set; }
    public int PairCount { get; set; }
}

public class StudentOption
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string TeacherNames { get; set; } = "";   // zaten eşleşmiş öğretmenler (bilgi amaçlı)
}

public class PairingFormViewModel
{
    public string? TeacherId { get; set; }
    public List<string> StudentIds { get; set; } = new();

    // Eşleşmenin kapsadığı dersler: AllCourses işaretliyse öğretmen tüm derslerden sorumludur
    public bool AllCourses { get; set; } = true;
    public List<int> CourseIds { get; set; } = new();
    public List<SelectListItem> Courses { get; set; } = new();

    public List<SelectListItem> Teachers { get; set; } = new();
    public List<StudentOption> Students { get; set; } = new();
}
