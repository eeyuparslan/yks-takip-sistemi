using EntityLayer;
using Microsoft.AspNetCore.Identity;

namespace CoreYKS.Infrastructure;

// Her istekte: pasif kullanıcının oturumunu kapatır, şifresini değiştirmesi gereken
// kullanıcıyı şifre değiştirme sayfasına zorlar (FR-04, FR-10).
public class UserStatusMiddleware
{
    private readonly RequestDelegate _next;

    public UserStatusMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(
        HttpContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var user = await userManager.GetUserAsync(context.User);

            if (user is null || !user.IsActive)
            {
                await signInManager.SignOutAsync();
                context.Response.Redirect("/Account/Login");
                return;
            }

            if (user.MustChangePassword && !context.Request.Path.StartsWithSegments("/Account"))
            {
                context.Response.Redirect("/Account/ChangePassword");
                return;
            }

            context.Items["CurrentUser"] = user;   // layout'ta ad göstermek için
        }

        await _next(context);
    }
}
