using EntityLayer;

namespace CoreYKS.Infrastructure;

public static class RoleNames
{
    // Sıra, ekranda görünme sırasıdır
    public static readonly Dictionary<string, string> All = new()
    {
        [Roles.Student] = "Öğrenci",
        [Roles.Teacher] = "Öğretmen",
        [Roles.Admin] = "Yönetici",
    };

    public static string Display(string role) => All.TryGetValue(role, out var name) ? name : role;
}
