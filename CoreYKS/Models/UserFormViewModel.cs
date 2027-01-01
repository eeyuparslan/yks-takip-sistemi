using System.ComponentModel.DataAnnotations;

namespace CoreYKS.Models;

// Hem "yeni kullanıcı" hem "düzenle" ekranı için kullanılır
public class UserFormViewModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Ad soyad gerekli.")]
    [Display(Name = "Ad soyad")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Kullanıcı adı gerekli.")]
    [RegularExpression(@"^\S+$", ErrorMessage = "Kullanıcı adı boşluk içeremez.")]
    [Display(Name = "Kullanıcı adı")]
    public string UserName { get; set; } = "";

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [Display(Name = "E-posta (isteğe bağlı)")]
    public string? Email { get; set; }

    public List<string> SelectedRoles { get; set; } = new();

    // Yalnızca düzenlemede: doluysa yönetici şifreyi doğrudan bu değere ayarlar (boşsa şifre değişmez)
    [DataType(DataType.Password)]
    [Display(Name = "Yeni şifre")]
    public string? NewPassword { get; set; }

    // Yönetici şifreyi belirlediyse kullanıcı ilk girişte değiştirmek zorunda kalsın mı?
    public bool MustChangePassword { get; set; } = true;

    // Ekran seçenekleri (formdan gelmez, sunucu doldurur)
    public Dictionary<string, string> AllRoles { get; set; } = new();
}
