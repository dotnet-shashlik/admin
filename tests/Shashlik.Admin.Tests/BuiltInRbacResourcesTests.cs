using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Models;
using Shashlik.Admin.Resources;
using Shashlik.Admin.Services;
using Xunit;

namespace Shashlik.Admin.Tests;

public class BuiltInRbacResourcesTests
{
    [Fact]
    public async Task AdminSeeder_IsIdempotentAndSeedsDefaultPermissions()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();

        await AdminSeeder.SeedAsync(harness.Db, auth);
        await AdminSeeder.SeedAsync(harness.Db, auth); // 重复执行不产生脏数据

        Assert.Equal(1, await harness.Db.AdminRoles.CountAsync());
        Assert.Equal(1, await harness.Db.AdminUsers.CountAsync());
        Assert.Equal(7, await harness.Db.AdminMenus.CountAsync());
        Assert.Equal(7, await harness.Db.AdminPermissions.CountAsync());
        Assert.Equal(1, await harness.Db.AdminRolePermissions.CountAsync());
    }

    [Fact]
    public void AdminAuthService_HashesAndVerifiesPassword()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        var user = new AdminUser { Username = "u1", Name = "U1" };

        var hash = auth.HashPassword(user, "S3cret!");
        user.PasswordHash = hash;

        Assert.True(auth.VerifyPassword(user, "S3cret!"));
        Assert.False(auth.VerifyPassword(user, "wrong"));
        user.PasswordHash = string.Empty;
        Assert.False(auth.VerifyPassword(user, "S3cret!"));
    }

    [Fact]
    public async Task AdminUserResource_SyncsRolesAndProtectsDefaultAdmin()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var editorRole = new AdminRole { Name = "编辑", Slug = "editor" };
        harness.Db.AdminRoles.Add(editorRole);
        await harness.Db.SaveChangesAsync();

        var userRes = new AdminUserResource();

        // 新增用户并分配 editor 角色
        var created = await userRes.CreateAsync(harness.Services, new Dictionary<string, string?>
        {
            ["Username"] = "u_editor",
            ["Name"] = "运营",
            ["PlainPassword"] = "pass123",
            ["RoleIds"] = editorRole.Id.ToString(),
            ["IsEnabled"] = "true"
        });
        Assert.True(created.Success);
        var uid = int.Parse(created.SavedKey!);
        var assignedRoleIds = await harness.Db.AdminRoleUsers.Where(x => x.UserId == uid).Select(x => x.RoleId).ToListAsync();
        Assert.Equal(new[] { editorRole.Id }, assignedRoleIds);

        // 重复用户名拦截
        var dup = await userRes.CreateAsync(harness.Services, new Dictionary<string, string?>
        {
            ["Username"] = "u_editor",
            ["Name"] = "重复",
            ["PlainPassword"] = "pass123"
        });
        Assert.False(dup.Success);
        Assert.Contains("已存在", dup.ErrorMessage);

        // 默认 admin 不允许删除、不允许禁用、不允许移除 administrator 角色
        var defaultAdmin = await harness.Db.AdminUsers.SingleAsync(u => u.Username == "admin");
        var (delOk, delErr) = await userRes.DeleteAsync(harness.Services, defaultAdmin.Id.ToString());
        Assert.False(delOk);
        Assert.Contains("不能删除", delErr);

        var stripRole = await userRes.UpdateAsync(harness.Services, defaultAdmin.Id.ToString(), new Dictionary<string, string?>
        {
            ["Username"] = "admin",
            ["Name"] = "Administrator",
            ["RoleIds"] = editorRole.Id.ToString(),
            ["IsEnabled"] = "true"
        });
        Assert.False(stripRole.Success);
        Assert.Contains("超级管理员角色", stripRole.ErrorMessage);
    }

    [Fact]
    public async Task AdminRoleResource_SyncsMenusAndPermissionsAndProtectsSuperRole()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var roleRes = new AdminRoleResource();
        var menu1 = await harness.Db.AdminMenus.FirstAsync();
        var perm1 = await harness.Db.AdminPermissions.SingleAsync(p => p.Slug == "users");

        var created = await roleRes.CreateAsync(harness.Services, new Dictionary<string, string?>
        {
            ["Name"] = "审核员",
            ["Slug"] = "auditor",
            ["MenuIds"] = menu1.Id.ToString(),
            ["PermissionIds"] = perm1.Id.ToString()
        });
        Assert.True(created.Success);
        var rid = int.Parse(created.SavedKey!);

        Assert.Equal(new[] { menu1.Id }, await harness.Db.AdminRoleMenus.Where(x => x.RoleId == rid).Select(x => x.MenuId).ToListAsync());
        Assert.Equal(new[] { perm1.Id }, await harness.Db.AdminRolePermissions.Where(x => x.RoleId == rid).Select(x => x.PermissionId).ToListAsync());

        // 清空勾选应同步删除中间表记录
        var cleared = await roleRes.UpdateAsync(harness.Services, rid.ToString(), new Dictionary<string, string?>
        {
            ["Name"] = "审核员",
            ["Slug"] = "auditor",
            ["MenuIds"] = "",
            ["PermissionIds"] = ""
        });
        Assert.True(cleared.Success);
        Assert.Empty(await harness.Db.AdminRoleMenus.Where(x => x.RoleId == rid).ToListAsync());
        Assert.Empty(await harness.Db.AdminRolePermissions.Where(x => x.RoleId == rid).ToListAsync());

        // 不能删除内置 administrator 角色
        var superRole = await harness.Db.AdminRoles.SingleAsync(r => r.Slug == ShashlikAdminConstants.SuperAdminRoleSlug);
        var (delOk, delErr) = await roleRes.DeleteAsync(harness.Services, superRole.Id.ToString());
        Assert.False(delOk);
        Assert.Contains("不能删除", delErr);
    }

    [Fact]
    public async Task AdminPermissionResource_RejectsDuplicateSlug()
    {
        using var harness = new AdminTestHarness();
        var auth = harness.Services.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(harness.Db, auth);

        var permRes = new AdminPermissionResource();
        var dup = await permRes.CreateAsync(harness.Services, new Dictionary<string, string?>
        {
            ["Name"] = "重复权限",
            ["Slug"] = "users",
            ["HttpPath"] = "/admin/users*"
        });

        Assert.False(dup.Success);
        Assert.Contains("已存在", dup.ErrorMessage);
    }
}
