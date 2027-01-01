namespace CoreYKS.Infrastructure;

// AlsoActive: bu maddenin "aktif" sayılacağı ek sayfalar (ör. liste için Create/Edit)
// Short: telefondaki alt menüde görünen kısa ad
public record NavItem(string Text, string Icon, string Controller, string Action,
                      string[]? AlsoActive = null, string? Short = null);

// Rol bazlı menüler. Yeni sayfa eklendikçe buraya satır eklenir.
public static class NavMenu
{
    // Hangi controller hangi portala (menüye) ait?
    private static string Portal(string controller) => controller.ToLowerInvariant() switch
    {
        "admin" or "courses" or "teacherstudents" or "curriculum" or "exams" or "reports" or "import" => "admin",
        "teacher" or "teacherhomework" or "teacherexams" => "teacher",
        "student" or "studentexams" or "studenthomework" => "student",
        _ => ""
    };

    public static IReadOnlyList<NavItem> For(string controller) => Portal(controller) switch
    {
        "admin" => new NavItem[]
        {
            new("Yönetim Paneli", "admin_panel_settings", "Admin", "Index", null, "Panel"),
            new("Kullanıcılar", "manage_accounts", "Admin", "Users", new[] { "Create", "Edit" }, "Kişiler"),
            new("Eşleştirme", "swap_horiz", "TeacherStudents", "Index", new[] { "Create" }, "Eşleşme"),
            new("Dersler", "menu_book", "Courses", "Index", new[] { "Create", "Edit" }, "Ders"),
            new("Konu Listesi", "account_tree", "Curriculum", "Index", new[] { "CreateTopic", "EditTopic" }, "Konu"),
            new("Deneme Yönetimi", "quiz", "Exams", "Index", new[] { "Create", "Edit", "Details" }, "Deneme"),
            new("Raporlar", "analytics", "Reports", "Index", new[] { "Audit" }, "Rapor"),
            new("Toplu Aktarma", "upload_file", "Import", "Index", new[] { "Upload" }, "Aktar"),
            new("Duyurular", "campaign", "Announcements", "Index", null, "Duyuru"),
        },
        "teacher" => new NavItem[]
        {
            new("Genel Bakış", "dashboard", "Teacher", "Index", null, "Genel"),
            new("Öğrencilerim", "group", "Teacher", "Students", new[] { "Student" }, "Öğrenci"),
            new("Denemeler", "analytics", "TeacherExams", "Index", new[] { "Details" }, "Deneme"),
            new("Ödevler", "assignment", "TeacherHomework", "Index", new[] { "Create", "Details", "Review" }, "Ödev"),
            new("Mesaj Gönder", "mail", "Announcements", "Index", null, "Mesaj"),
        },
        "student" => new NavItem[]
        {
            new("Genel Bakış", "space_dashboard", "Student", "Index", null, "Genel"),
            new("Soru Girişi", "edit_square", "Student", "Entry", new[] { "EditEntry" }, "Soru"),
            new("Konu Takibi", "checklist_rtl", "Student", "Topics", new[] { "Topic" }, "Konu"),
            new("Denemeler", "analytics", "StudentExams", "Index", Array.Empty<string>(), "Deneme"),
            new("Ödevlerim", "assignment", "StudentHomework", "Index", new[] { "Submit" }, "Ödev"),
        },
        _ => Array.Empty<NavItem>()
    };

    public static string PortalName(string controller) => Portal(controller) switch
    {
        "admin" => "Yönetici",
        "teacher" => "Öğretmen",
        "student" => "Öğrenci",
        _ => ""
    };

    public static string ModuleName(string controller) => Portal(controller) switch
    {
        "admin" => "Yönetici Modülü",
        "teacher" => "Öğretmen Modülü",
        "student" => "Öğrenci Modülü",
        _ => ""
    };
}
