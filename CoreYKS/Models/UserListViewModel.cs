namespace CoreYKS.Models;

public class UserListViewModel
{
    public List<UserListItemViewModel> Items { get; set; } = new();

    // Filtreler
    public string? Search { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }   // active / passive

    // Sayfalama
    public int Page { get; set; } = 1;
    public int PageSize { get; set; }
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }

    // Özet kutuları
    public int AllUsersCount { get; set; }
    public int StudentCount { get; set; }
    public int TeacherCount { get; set; }
    public int AdminCount { get; set; }

    public Dictionary<string, string> RoleOptions { get; set; } = new();
}
