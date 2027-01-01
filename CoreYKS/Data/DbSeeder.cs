using DataAccessLayer;
using EntityLayer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CoreYKS.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        var db = sp.GetRequiredService<ApplicationDbContext>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        // ---------- Roller ----------
        string[] roles = { Roles.Student, Roles.Teacher, Roles.Admin };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // ---------- Dersler ----------
        if (!await db.Courses.AnyAsync())
        {
            db.Courses.Add(new Course { Name = "Matematik" });
            await db.SaveChangesAsync();
        }

        // ---------- İlk admin ----------
        // E-posta ve şifre koda yazılmaz; yapılandırmadan okunur.
        var email = config["SeedAdmin:Email"];
        var password = config["SeedAdmin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("SeedAdmin:Email / SeedAdmin:Password tanımlı değil, admin oluşturulmadı.");
            return;
        }

        if (await userManager.FindByEmailAsync(email) is null)
        {
            var admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Sistem Yöneticisi",
                IsActive = true,
                MustChangePassword = true
            };

            var result = await userManager.CreateAsync(admin, password);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(admin, Roles.Admin);
            else
                logger.LogError("Admin oluşturulamadı: {Errors}",
                    string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }
}
