using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;
using Xunit;

namespace Shashlik.Admin.Tests;

public class AdminMenuServiceTests
{
    [Fact]
    public async Task SuperAdmin_SeesFullMenuTree()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var admin = harness.Db.AdminUsers.Single(u => u.Username == "admin");
        using var scope = harness.CreateScopeWithUser(admin);
        var menuService = scope.ServiceProvider.GetRequiredService<IAdminMenuService>();

        var tree = await menuService.GetMenuTreeAsync();
        Assert.Equal(2, tree.Count);
        Assert.Equal("仪表盘", tree[0].Menu.Title);
        Assert.Equal("系统管理", tree[1].Menu.Title);
        Assert.Equal(5, tree[1].Children.Count);
    }

    [Fact]
    public async Task NormalRole_AutoKeepsParentFolderAndPrunesEmptyFolders()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var productsMenu = new AdminMenu { Title = "商品管理", Icon = "box", Uri = "products", Sort = 10 };
        harness.Db.AdminMenus.Add(productsMenu);

        var role = new AdminRole { Name = "商品编辑", Slug = "editor" };
        var user = new AdminUser { Username = "editor01", Name = "编辑", PasswordHash = "x", IsEnabled = true };
        harness.Db.AdminRoles.Add(role);
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        harness.Db.AdminRoleUsers.Add(new AdminRoleUser { RoleId = role.Id, UserId = user.Id });
        // 仅勾选“商品管理”和系统管理下的“操作日志”（未显式勾选“系统管理”父分组）
        var logsMenu = harness.Db.AdminMenus.Single(m => m.Uri == "operation-logs");
        harness.Db.AdminRoleMenus.AddRange(
            new AdminRoleMenu { RoleId = role.Id, MenuId = productsMenu.Id },
            new AdminRoleMenu { RoleId = role.Id, MenuId = logsMenu.Id }
        );
        await harness.Db.SaveChangesAsync();

        using var scope = harness.CreateScopeWithUser(user);
        var menuService = scope.ServiceProvider.GetRequiredService<IAdminMenuService>();

        var tree = await menuService.GetMenuTreeAsync();
        Assert.Equal(2, tree.Count);
        Assert.Equal("商品管理", tree[0].Menu.Title);
        Assert.Equal("系统管理", tree[1].Menu.Title);
        Assert.Single(tree[1].Children);
        Assert.Equal("操作日志", tree[1].Children[0].Menu.Title);

        // GetAllMenuTreeAsync 仍返回完整菜单树
        var full = await menuService.GetAllMenuTreeAsync();
        Assert.Equal(3, full.Count);
        Assert.Equal(5, full.Single(n => n.Menu.Title == "系统管理").Children.Count);
    }

    [Fact]
    public async Task NormalRole_WithoutChildInFolder_PrunesEmptyFolder()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var role = new AdminRole { Name = "只看仪表盘", Slug = "viewer" };
        var user = new AdminUser { Username = "viewer01", Name = "访客", PasswordHash = "x", IsEnabled = true };
        harness.Db.AdminRoles.Add(role);
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        var dashboardMenu = harness.Db.AdminMenus.Single(m => m.Uri == "");
        var systemFolder = harness.Db.AdminMenus.Single(m => m.Title == "系统管理");
        harness.Db.AdminRoleUsers.Add(new AdminRoleUser { RoleId = role.Id, UserId = user.Id });
        // 即使误勾选了空分组“系统管理”但没勾任何子菜单，空分组也应被裁剪
        harness.Db.AdminRoleMenus.AddRange(
            new AdminRoleMenu { RoleId = role.Id, MenuId = dashboardMenu.Id },
            new AdminRoleMenu { RoleId = role.Id, MenuId = systemFolder.Id }
        );
        await harness.Db.SaveChangesAsync();

        using var scope = harness.CreateScopeWithUser(user);
        var menuService = scope.ServiceProvider.GetRequiredService<IAdminMenuService>();

        var tree = await menuService.GetMenuTreeAsync();
        Assert.Single(tree);
        Assert.Equal("仪表盘", tree[0].Menu.Title);
    }
}
