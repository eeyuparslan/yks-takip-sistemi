namespace EntityLayer;

// Ödev, hedefe (sınıf / öğrenci) göre öğrenci başına bir satır olarak açılır.
// Böylece "teslim etmeyenler" listesi basit bir sorgu olur.
public class HomeworkAssignment
{
    public int Id { get; set; }

    public int HomeworkId { get; set; }
    public Homework Homework { get; set; } = null!;

    public string StudentId { get; set; } = "";
    public ApplicationUser Student { get; set; } = null!;

    public int? TargetSchoolClassId { get; set; }   // sınıfa verildiyse hangi sınıf
    public HomeworkStatus Status { get; set; } = HomeworkStatus.Pending;

    public HomeworkSubmission? Submission { get; set; }
}
