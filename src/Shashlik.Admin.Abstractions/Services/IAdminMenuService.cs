using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public class MenuTreeNode
{
    public AdminMenu Menu { get; set; } = null!;
    public List<MenuTreeNode> Children { get; set; } = new();
}

public interface IAdminMenuService
{
    Task<List<MenuTreeNode>> GetMenuTreeAsync();
}
