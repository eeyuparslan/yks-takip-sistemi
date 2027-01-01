namespace EntityLayer;

public class HomeworkSubmission
{
    public int Id { get; set; }

    public int HomeworkAssignmentId { get; set; }
    public HomeworkAssignment HomeworkAssignment { get; set; } = null!;

    public int? Correct { get; set; }
    public int? Wrong { get; set; }
    public int? Blank { get; set; }
    public string? FilePath { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public bool IsLate { get; set; }

    public string? TeacherComment { get; set; }
    public decimal? Score { get; set; }
    public string? ReviewedById { get; set; }
    public DateTime? ReviewedAt { get; set; }
}
