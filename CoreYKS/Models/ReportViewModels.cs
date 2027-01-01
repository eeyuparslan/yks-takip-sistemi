namespace CoreYKS.Models;

public class TeacherReportRow
{
    public string? TeacherName { get; set; }
    public int Students { get; set; }
    public int Last7Questions { get; set; }
    public int Inactive { get; set; }
    public int PendingReview { get; set; }       // incelenmeyi bekleyen ödev teslimi
    public int PendingVerification { get; set; } // onay bekleyen konu
}

public class ReportsIndexViewModel
{
    public int ActiveStudents { get; set; }
    public int ActiveTeachers { get; set; }
    public int Last7Questions { get; set; }
    public int Last30Questions { get; set; }
    public int InactiveStudents { get; set; }
    public int InactiveDays { get; set; }
    public int HomeworkDue { get; set; }          // süresi gelmiş atama sayısı
    public int HomeworkDone { get; set; }         // bunlardan teslim edilmiş olanlar
    public int ExamCount { get; set; }
    public int UnpairedStudents { get; set; }     // öğretmeni olmayan aktif öğrenci
    public List<TeacherReportRow> Teachers { get; set; } = new();

    public int? HomeworkRate => HomeworkDue == 0 ? null : (int)Math.Round(HomeworkDone * 100.0 / HomeworkDue);
}

public class AuditRow
{
    public DateTime At { get; set; }
    public string? ActionText { get; set; }
    public string? UserName { get; set; }
    public string? EntityName { get; set; }
    public string? Details { get; set; }
}

public class AuditViewModel
{
    public List<AuditRow> Rows { get; set; } = new();
    public List<(string Code, string Text)> Actions { get; set; } = new();
    public string? Action { get; set; }
    public int Page { get; set; }
    public int TotalPages { get; set; }
}

// Öğretmenin öğrenci için yazdırabileceği özet rapor
public class StudentReportViewModel
{
    public string? FullName { get; set; }
    public string? UserName { get; set; }
    public DateTime GeneratedAt { get; set; }

    public int Last7Total { get; set; }
    public int Last30Total { get; set; }
    public int ActiveDays { get; set; }          // son 30 günde soru girilen gün sayısı
    public int? CorrectRate { get; set; }
    public int? WeeklyGoal { get; set; }
    public decimal? TargetNet { get; set; }

    public int TopicsTotal { get; set; }
    public int TopicsCompleted { get; set; }
    public int TopicsVerified { get; set; }
    public int TopicsInProgress { get; set; }

    public List<ExamNetPoint> Exams { get; set; } = new();

    public int HomeworkTotal { get; set; }
    public int HomeworkApproved { get; set; }
    public int HomeworkOpen { get; set; }
    public int HomeworkWaiting { get; set; }
    public int HomeworkLate { get; set; }
}
