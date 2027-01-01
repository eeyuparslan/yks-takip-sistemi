using CoreYKS.Models;
using EntityLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CoreYKS.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    // Panel rolleri, öncelik sırasıyla ve ekranda görünen adlarıyla
    private static readonly (string Role, string Display)[] PanelRoles =
    {
        (Roles.Admin, "Yönetici"),
        (Roles.Teacher, "Öğretmen"),
        (Roles.Student, "Öğrenci"),
    };

    public AccountController(SignInManager<ApplicationUser> signInManager,
                             UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    // ---------------- GİRİŞ ----------------
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var current = await _userManager.GetUserAsync(User);
            if (current is not null)
                return await RedirectAfterLoginAsync(current, null);
        }
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var input = model.UserNameOrEmail.Trim();
        // E-posta (@ içeriyorsa) önce e-posta, bulunamazsa kullanıcı adı olarak aranır
        var user = input.Contains('@')
            ? (await _userManager.FindByEmailAsync(input) ?? await _userManager.FindByNameAsync(input))
            : await _userManager.FindByNameAsync(input);

        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError("", "Kullanıcı adı veya şifre hatalı.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "Çok fazla hatalı deneme yapıldı. Hesabınız geçici olarak kilitlendi, lütfen daha sonra tekrar deneyin.");
            return View(model);
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Kullanıcı adı veya şifre hatalı.");
            return View(model);
        }

        return await RedirectAfterLoginAsync(user, model.ReturnUrl);
    }

    // ---------------- ROL SEÇİMİ ----------------
    // Not: Bu yalnızca hangi panelin açılacağını belirler. Yetki kontrolü her istekte,
    // kullanıcının gerçek rollerine göre sunucuda yapılır.
    [HttpGet, Authorize]
    public async Task<IActionResult> SelectRole()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        var roles = await GetPanelRolesAsync(user);
        if (roles.Count == 0) return await NoRoleAsync();
        if (roles.Count == 1) return RedirectToPanel(roles[0]);

        var model = new SelectRoleViewModel { FullName = user.FullName };
        foreach (var r in roles)
            model.Options[r] = PanelRoles.First(p => p.Role == r).Display;

        return View(model);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> SelectRole(string role)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        var roles = await GetPanelRolesAsync(user);
        if (!roles.Contains(role))
            return RedirectToAction(nameof(SelectRole));

        return RedirectToPanel(role);
    }

    // ---------------- ŞİFRE DEĞİŞTİRME ----------------
    [HttpGet, Authorize]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.GetUserAsync(User);
        if (user is null) return RedirectToAction(nameof(Login));

        if (model.CurrentPassword == model.NewPassword)
        {
            ModelState.AddModelError("", "Yeni şifre mevcut şifreden farklı olmalı.");
            return View(model);
        }

        var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError("", Translate(e));
            return View(model);
        }

        user.MustChangePassword = false;
        await _userManager.UpdateAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        return await RedirectAfterLoginAsync(user, null);
    }

    // ---------------- ÇIKIŞ / YETKİSİZ ----------------
    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // ---------------- YARDIMCILAR ----------------
    private async Task<IActionResult> RedirectAfterLoginAsync(ApplicationUser user, string? returnUrl)
    {
        if (user.MustChangePassword)
            return RedirectToAction(nameof(ChangePassword));

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        var roles = await GetPanelRolesAsync(user);
        if (roles.Count == 0) return await NoRoleAsync();
        if (roles.Count == 1) return RedirectToPanel(roles[0]);

        return RedirectToAction(nameof(SelectRole));
    }

    private async Task<List<string>> GetPanelRolesAsync(ApplicationUser user)
    {
        var owned = await _userManager.GetRolesAsync(user);
        return PanelRoles.Where(p => owned.Contains(p.Role)).Select(p => p.Role).ToList();
    }

    private async Task<IActionResult> NoRoleAsync()
    {
        await _signInManager.SignOutAsync();
        TempData["Error"] = "Hesabınıza henüz bir rol atanmamış. Lütfen yöneticiyle görüşün.";
        return RedirectToAction(nameof(Login));
    }

    private IActionResult RedirectToPanel(string role) => role switch
    {
        Roles.Admin => RedirectToAction("Index", "Admin"),
        Roles.Teacher => RedirectToAction("Index", "Teacher"),
        _ => RedirectToAction("Index", "Student"),
    };

    private static string Translate(IdentityError e) => e.Code switch
    {
        "PasswordMismatch" => "Mevcut şifre hatalı.",
        "PasswordTooShort" => "Yeni şifre en az 8 karakter olmalı.",
        "PasswordRequiresDigit" => "Yeni şifre en az bir rakam içermeli.",
        "PasswordRequiresUpper" => "Yeni şifre en az bir büyük harf içermeli.",
        "PasswordRequiresLower" => "Yeni şifre en az bir küçük harf içermeli.",
        "PasswordRequiresNonAlphanumeric" => "Yeni şifre en az bir özel karakter içermeli.",
        _ => "Şifre değiştirilemedi: " + e.Description
    };
}
