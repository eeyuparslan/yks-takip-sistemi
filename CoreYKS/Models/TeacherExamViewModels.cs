using EntityLayer;

namespace CoreYKS.Models;

// ---------- Öğretmen (salt okunur) ----------
public class TeacherExamRow
{
    public int ExamId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public string ExamType { get; set; } = "";
    public int StudentCount { get; set; }      // öğretmenin öğrencileri
    public int WithResult { get; set; }        // sonucu girilmiş
    public int NotAttended { get; set; }
    public decimal? AverageNet { get; set; }
    public bool IsFuture { get; set; }
}

public class TeacherExamsViewModel
{
    public int StudentCount { get; set; }
    public List<TeacherExamRow> Items { get; set; } = new();
}

public class TeacherExamSectionCell
{
    public string Name { get; set; } = "";
    public int? QuestionCount { get; set; }
    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }
    public decimal? Net { get; set; }
    public bool Entered => Correct.HasValue;
}

public class TeacherExamStudentRow
{
    public string StudentId { get; set; } = "";
    public string StudentName { get; set; } = "";
    public AttendanceStatus Status { get; set; }
    public decimal? Net { get; set; }
    public List<TeacherExamSectionCell> Sections { get; set; } = new();
}

public class TeacherExamDetailsViewModel
{
    public int ExamId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly Date { get; set; }
    public string ExamType { get; set; } = "";
    public decimal CorrectCoefficient { get; set; }
    public decimal WrongCoefficient { get; set; }
    public decimal? AverageNet { get; set; }
    public List<TeacherExamStudentRow> Rows { get; set; } = new();
}
