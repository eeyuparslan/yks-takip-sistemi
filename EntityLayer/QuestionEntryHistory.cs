namespace EntityLayer;

// Düzenleme / silme geçmişi (FR-26, 5.1 değişiklik geçmişi)
public class QuestionEntryHistory
{
    public int Id { get; set; }

    public int? QuestionEntryId { get; set; }
    public QuestionEntry? QuestionEntry { get; set; } = null!;

    public string Action { get; set; } = "";          // Updated / Deleted
    public string OldValuesJson { get; set; } = "";
    public string ChangedById { get; set; } = "";
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}
