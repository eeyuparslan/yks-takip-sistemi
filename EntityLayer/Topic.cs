namespace EntityLayer;

// Ders > Konu (2 seviye)
public class Topic
{
    public int Id { get; set; }

    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
}
