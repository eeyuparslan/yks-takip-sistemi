namespace EntityLayer;

// Öğretmen – öğrenci eşleştirmesi. Öğretmen yalnızca kendisiyle eşleşen öğrencileri görür.
public class TeacherStudent
{
    public int Id { get; set; }

    public string TeacherId { get; set; } = "";
    public ApplicationUser Teacher { get; set; } = null!;

    public string StudentId { get; set; } = "";
    public ApplicationUser Student { get; set; } = null!;

    // Eşleşmenin kapsadığı ders. Boşsa (null) öğretmen bu öğrencinin TÜM derslerinden sorumludur.
    // Doluysa öğretmen yalnızca bu dersin konu durumlarını yönetebilir ve onaylayabilir.
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
}
