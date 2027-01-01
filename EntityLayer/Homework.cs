namespace EntityLayer;

public class Homework
{
    public int Id { get; set; }

    public string TeacherId { get; set; } = "";
    public ApplicationUser Teacher { get; set; } = null!;

    public string Title { get; set; } = "";

    public int? TopicId { get; set; }
    public Topic? Topic { get; set; }

    public int? QuestionCount { get; set; }
    public string? Source { get; set; }
    public string? PageInfo { get; set; }
    public string? Description { get; set; }
    public string? AttachmentPath { get; set; }

    public DateTime DueDate { get; set; }
    public bool IsCancelled { get; set; }
    public bool IsTemplate { get; set; }         // FR-65
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<HomeworkAssignment> Assignments { get; set; } = new();
}
