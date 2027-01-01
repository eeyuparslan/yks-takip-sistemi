using Microsoft.AspNetCore.Identity;

namespace EntityLayer;

// Roller (Student, MathTeacher, Counselor, Admin) Identity'nin AspNetRoles / AspNetUserRoles
// tablolarında tutulur; bir kullanıcının birden fazla rolü olabilir (FR-03, FR-12).
public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;             // pasife alma (FR-10)
    public bool MustChangePassword { get; set; } = true;   // ilk girişte şifre değiştirme (FR-04)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Öğrencinin kendi koyduğu hedef: son 7 günde çözmek istediği soru sayısı (boşsa hedef yok)
    public int? WeeklyQuestionGoal { get; set; }

    // Öğrencinin kendi koyduğu deneme net hedefi (boşsa hedef yok)
    public decimal? TargetNet { get; set; }
}
