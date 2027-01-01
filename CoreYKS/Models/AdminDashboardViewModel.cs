namespace CoreYKS.Models;

public class AdminDashboardViewModel
{
    public int StudentCount { get; set; }
    public int TeacherCount { get; set; }
    public int AdminCount { get; set; }
    public int ActiveUserCount { get; set; }
    public int InactiveUserCount { get; set; }
    public int UnassignedStudentCount { get; set; }   // öğretmeni olmayan öğrenciler
    public List<AuditItem> RecentLogs { get; set; } = new();
    public AdminExamSummary? LatestExam { get; set; }
}

public class AuditItem
{
    public DateTime At { get; set; }
    public string ActorName { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Details { get; set; }
}
