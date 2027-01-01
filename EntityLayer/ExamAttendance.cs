namespace EntityLayer;

// Katılım durumu, sonuç girilip girilmediğinden bağımsız ayrıca tutulur.
public class ExamAttendance
{
    public int Id { get; set; }

    public int ExamId { get; set; }
    public Exam Exam { get; set; } = null!;

    public string StudentId { get; set; } = "";
    public ApplicationUser Student { get; set; } = null!;

    public AttendanceStatus Status { get; set; } = AttendanceStatus.Unknown;
    public string? UpdatedById { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
