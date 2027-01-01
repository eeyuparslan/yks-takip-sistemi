using System.ComponentModel.DataAnnotations;

namespace CoreYKS.Models;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Mevcut şifre gerekli.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mevcut şifre")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre gerekli.")]
    [MinLength(8, ErrorMessage = "Yeni şifre en az 8 karakter olmalı.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni şifre")]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Yeni şifre tekrarı gerekli.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Yeni şifreler eşleşmiyor.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni şifre (tekrar)")]
    public string ConfirmPassword { get; set; } = "";
}
