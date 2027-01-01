using EntityLayer;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoreYKS.Models;

// Bir öğrencinin bir denemedeki toplam neti (grafik ve listeler için)
public record ExamNetPoint(int ExamId, string Name, DateOnly Date, decimal Net, int SectionsEntered, int SectionsTotal);

public class NetChartModel
{
    public List<ExamNetPoint> Points { get; set; } = new();
}

// ---------- Yönetici ----------
public class ExamListRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public string ExamType { get; set; } = "";
    public int SectionCount { get; set; }
    public int Attended { get; set; }
    public int NotAttended { get; set; }
    public int Excused { get; set; }
    public int Unknown { get; set; }
    public int Missing { get; set; }      // katıldı ama sonucu eksik
    public bool HasResults { get; set; }
}

public class ExamListViewModel
{
    public List<ExamListRow> Items { get; set; } = new();
    public int ActiveStudentCount { get; set; }
}

public class ExamSectionInput
{
    public int? Id { get; set; }
    public string? Name { get; set; }
    public int? QuestionCount { get; set; }
}

public class ExamFormViewModel
{
    public int? Id { get; set; }
    public string? Name { get; set; }
    public DateOnly ExamDate { get; set; }
    public string? ExamType { get; set; }

    // Katsayılar metin olarak alınır ("0.25" veya "0,25"); kültürden bağımsız çözümlenir ve varsayılmaz
    public string? CorrectCoefficientText { get; set; }
    public string? WrongCoefficientText { get; set; }

    public List<ExamSectionInput> Sections { get; set; } = new();
    public bool HasResults { get; set; }
}

public class AttendanceRow
{
    public string StudentId { get; set; } = "";
    public string StudentName { get; set; } = "";
    public AttendanceStatus Status { get; set; }
    public int SectionsEntered { get; set; }
    public decimal? Net { get; set; }
}

public class ExamDetailsViewModel
{
    public int ExamId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public string ExamType { get; set; } = "";
    public decimal CorrectCoefficient { get; set; }
    public decimal WrongCoefficient { get; set; }
    public int SectionCount { get; set; }
    public List<string> SectionNames { get; set; } = new();
    public List<AttendanceRow> Rows { get; set; } = new();
}

public class AdminExamSummary
{
    public int ExamId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public int Attended { get; set; }
    public int NotAttended { get; set; }
    public int Excused { get; set; }
    public int Unknown { get; set; }
    public int Missing { get; set; }
}

// ---------- Öğrenci ----------
public class StudentExamRow
{
    public int ExamId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public string ExamType { get; set; } = "";
    public int SectionsTotal { get; set; }
    public int SectionsEntered { get; set; }
    public decimal? Net { get; set; }
    public AttendanceStatus Attendance { get; set; }
    public bool IsFuture { get; set; }
}

public class StudentExamsViewModel
{
    public List<StudentExamRow> Rows { get; set; } = new();
    public List<ExamNetPoint> Recent { get; set; } = new();   // son 5 deneme (eskiden yeniye)
}

public class ExamEntrySection
{
    public int SectionId { get; set; }
    public string? Name { get; set; }
    public int? QuestionCount { get; set; }
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }
}

public class ExamEntryViewModel
{
    public int ExamId { get; set; }
    public string StudentId { get; set; } = "";
    public string? StudentName { get; set; }
    public string? ExamName { get; set; }
    public DateOnly ExamDate { get; set; }
    public string? ExamType { get; set; }
    public decimal CorrectCoefficient { get; set; }
    public decimal WrongCoefficient { get; set; }
    public List<ExamEntrySection> Sections { get; set; } = new();
}
