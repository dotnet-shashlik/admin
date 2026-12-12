using Microsoft.EntityFrameworkCore;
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

public class AdminMenuService : IAdminMenuService
{
    private readonly ShashlikAdminDbContext _db;

    public AdminMenuService(ShashlikAdminDbContext db)
    {
        _db = db;
    }

    public async Task<List<MenuTreeNode>> GetMenuTreeAsync()
    {
        var all = await _db.AdminMenus
            .AsNoTracking()
            .OrderBy(x => x.Sort)
            .ThenBy(x => x.Id)
            .ToListAsync();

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
}
