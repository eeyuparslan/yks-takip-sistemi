namespace CoreYKS.Models;

public class DeleteCountRow
{
    public string Label { get; set; } = "";
    public int Count { get; set; }
}

public class UserDeleteViewModel
{
    public string Id { get; set; } = "";
    public string FullName { get; set; } = "";
    public string UserName { get; set; } = "";
    public string RoleText { get; set; } = "";
    public bool IsActive { get; set; }

    // Silinemiyorsa nedeni (kendi hesabı, son yönetici)
    public string? Blocker { get; set; }

    // Kullanıcıyla birlikte kalıcı olarak silinecek kayıtlar (yalnızca sayısı 0'dan büyük olanlar)
    public List<DeleteCountRow> Counts { get; set; } = new();
}
