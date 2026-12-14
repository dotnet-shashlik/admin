using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;
using Xunit;

namespace Shashlik.Admin.Tests;

public class AdminCurrentUserTests
{
    [Fact]
    public async Task UnauthenticatedUser_HasNoPermissions()
    {
        using var harness = new AdminTestHarness();
        using var scope = harness.CreateScopeWithUser(null);
        var currentUser = scope.ServiceProvider.GetRequiredService<IAdminCurrentUser>();

        Assert.False(currentUser.IsAuthenticated);
        Assert.Null(currentUser.UserId);
        Assert.False(await currentUser.IsAdministratorAsync());
        Assert.False(await currentUser.HasRoleAsync("administrator"));
        Assert.False(await currentUser.CanAsync("products"));
        Assert.False(await currentUser.CanAccessRouteAsync("GET", "/admin/products"));
    }

    [Fact]
    public async Task SuperAdmin_BypassesAllPermissionChecks()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var admin = harness.Db.AdminUsers.Single(u => u.Username == "admin");
        using var scope = harness.CreateScopeWithUser(admin);
        var currentUser = scope.ServiceProvider.GetRequiredService<IAdminCurrentUser>();

        Assert.True(currentUser.IsAuthenticated);
        Assert.Equal(admin.Id, currentUser.UserId);
        Assert.True(await currentUser.IsAdministratorAsync());
        Assert.True(await currentUser.HasRoleAsync("administrator"));
        Assert.True(await currentUser.CanAsync("any.arbitrary.permission"));
        Assert.True(await currentUser.CanAccessRouteAsync("DELETE", "/admin/anything/99"));
    }

    [Fact]
    public async Task NormalRoleUser_OnlyMatchesAssignedPermissions()
    {
        using var harness = new AdminTestHarness();
        var role = new AdminRole { Name = "商品编辑", Slug = "editor" };
        var perm = new AdminPermission { Name = "商品管理", Slug = "products", HttpMethod = "GET,POST", HttpPath = "/admin/products*" };
        var user = new AdminUser { Username = "editor01", Name = "运营", PasswordHash = "x", IsEnabled = true };
        harness.Db.AdminRoles.Add(role);
        harness.Db.AdminPermissions.Add(perm);
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        harness.Db.AdminRoleUsers.Add(new AdminRoleUser { RoleId = role.Id, UserId = user.Id });
        harness.Db.AdminRolePermissions.Add(new AdminRolePermission { RoleId = role.Id, PermissionId = perm.Id });
        await harness.Db.SaveChangesAsync();

        using var scope = harness.CreateScopeWithUser(user);
        var currentUser = scope.ServiceProvider.GetRequiredService<IAdminCurrentUser>();

        Assert.False(await currentUser.IsAdministratorAsync());
        Assert.True(await currentUser.HasRoleAsync("editor"));
        Assert.False(await currentUser.HasRoleAsync("administrator"));
        Assert.True(await currentUser.CanAsync("products"));
        Assert.False(await currentUser.CanAsync("users"));
        Assert.True(await currentUser.CanAccessRouteAsync("GET", "/admin/products"));
        Assert.True(await currentUser.CanAccessRouteAsync("POST", "/admin/products/create"));
        Assert.False(await currentUser.CanAccessRouteAsync("DELETE", "/admin/products"));
        Assert.False(await currentUser.CanAccessRouteAsync("GET", "/admin/users"));
    }

    [Fact]
    public async Task DisabledUser_IsDeniedEvenWithSuperAdminRole()
    {
        using var harness = new AdminTestHarness();
        var role = new AdminRole { Name = "超级管理员", Slug = ShashlikAdminConstants.SuperAdminRoleSlug };
        var user = new AdminUser { Username = "disabled_admin", Name = "停用", PasswordHash = "x", IsEnabled = false };
        harness.Db.AdminRoles.Add(role);
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        harness.Db.AdminRoleUsers.Add(new AdminRoleUser { RoleId = role.Id, UserId = user.Id });
        await harness.Db.SaveChangesAsync();

        using var scope = harness.CreateScopeWithUser(user);
        var currentUser = scope.ServiceProvider.GetRequiredService<IAdminCurrentUser>();

        Assert.False(await currentUser.IsAdministratorAsync());
        Assert.False(await currentUser.CanAsync("*"));
        Assert.False(await currentUser.CanAccessRouteAsync("GET", "/admin/users"));
    }
}
