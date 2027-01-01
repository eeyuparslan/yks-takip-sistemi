namespace CoreYKS.Models;

public class SelectRoleViewModel
{
    public string FullName { get; set; } = "";

    // Anahtar: rol adı (Roles.Admin vb.), Değer: ekranda görünen Türkçe ad
    public Dictionary<string, string> Options { get; set; } = new();
}
