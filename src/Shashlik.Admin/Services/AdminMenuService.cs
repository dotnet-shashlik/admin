using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public class AdminMenuService : IAdminMenuService
{
    private readonly ShashlikAdminDbContext _db;
    private readonly IAdminCurrentUser _currentUser;

    public AdminMenuService(ShashlikAdminDbContext db, IAdminCurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<MenuTreeNode>> GetAllMenuTreeAsync()
    {
        var all = await _db.AdminMenus
            .AsNoTracking()
            .OrderBy(x => x.Sort)
            .ThenBy(x => x.Id)
            .ToListAsync();

        return BuildTree(all);
    }

    public async Task<List<MenuTreeNode>> GetMenuTreeAsync()
    {
        if (!_currentUser.IsAuthenticated)
        {
            return new List<MenuTreeNode>();
        }

        var fullTree = await GetAllMenuTreeAsync();

        if (await _currentUser.IsAdministratorAsync())
        {
            return fullTree;
        }

        var roles = await _currentUser.GetRolesAsync();
        if (roles.Count == 0)
        {
            return new List<MenuTreeNode>();
        }

        var roleIds = roles.Select(r => r.Id).ToList();
        var allowedMenuIds = (await _db.AdminRoleMenus
            .AsNoTracking()
            .Where(x => roleIds.Contains(x.RoleId))
            .Select(x => x.MenuId)
            .Distinct()
            .ToListAsync())
            .ToHashSet();

        return FilterTree(fullTree, allowedMenuIds);
    }

    private static List<MenuTreeNode> BuildTree(List<AdminMenu> all)
    {
        var lookup = all.ToDictionary(x => x.Id, x => new MenuTreeNode { Menu = x });
        var roots = new List<MenuTreeNode>();

        foreach (var item in all)
        {
            var node = lookup[item.Id];
            if (item.ParentId.HasValue && lookup.TryGetValue(item.ParentId.Value, out var parent))
            {
                parent.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        return roots;
    }

    private static List<MenuTreeNode> FilterTree(List<MenuTreeNode> nodes, HashSet<int> allowedIds)
    {
        var result = new List<MenuTreeNode>();
        foreach (var node in nodes)
        {
            var isFolder = node.Children.Count > 0;
            if (isFolder)
            {
                var visibleChildren = FilterTree(node.Children, allowedIds);
                // 有可见子节点时自动保留父级；若无可见子节点且自身没有独立路由，则裁剪空分组
                if (visibleChildren.Count > 0 || (allowedIds.Contains(node.Menu.Id) && !string.IsNullOrWhiteSpace(node.Menu.Uri)))
                {
                    result.Add(new MenuTreeNode
                    {
                        Menu = node.Menu,
                        Children = visibleChildren
                    });
                }
            }
            else if (allowedIds.Contains(node.Menu.Id))
            {
                result.Add(new MenuTreeNode
                {
                    Menu = node.Menu
                });
            }
        }
        return result;
    }
}
