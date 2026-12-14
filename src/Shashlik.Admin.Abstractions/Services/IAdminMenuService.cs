using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public class MenuTreeNode
{
    public AdminMenu Menu { get; set; } = null!;
    public List<MenuTreeNode> Children { get; set; } = new();
}

public interface IAdminMenuService
{
    /// <summary>获取当前登录用户可见的菜单树（按角色权限过滤）</summary>
    Task<List<MenuTreeNode>> GetMenuTreeAsync();

    /// <summary>获取全量菜单树（用于角色管理分配菜单等后台配置场景）</summary>
    Task<List<MenuTreeNode>> GetAllMenuTreeAsync();
}
