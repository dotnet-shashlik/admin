using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public static class AdminSeeder
{
    public static async Task SeedAsync(ShashlikAdminDbContext db, IAdminAuthService authService)
    {
        if (!await db.AdminRoles.AnyAsync())
        {
            var adminRole = new AdminRole { Name = "超级管理员", Slug = ShashlikAdminConstants.SuperAdminRoleSlug };
            db.AdminRoles.Add(adminRole);
            await db.SaveChangesAsync();

            var adminUser = new AdminUser
            {
                Username = ShashlikAdminConstants.DefaultAdminUsername,
                Name = "Administrator",
                IsEnabled = true
            };
            adminUser.PasswordHash = authService.HashPassword(adminUser, ShashlikAdminConstants.DefaultAdminPassword);
            db.AdminUsers.Add(adminUser);
            await db.SaveChangesAsync();

            db.AdminRoleUsers.Add(new AdminRoleUser
            {
                RoleId = adminRole.Id,
                UserId = adminUser.Id
            });
            await db.SaveChangesAsync();
        }

        if (!await db.AdminMenus.AnyAsync())
        {
            var dashboard = new AdminMenu { Title = "仪表盘", Icon = "home", Uri = "", Sort = 1 };
            var systemGroup = new AdminMenu { Title = "系统管理", Icon = "settings", Uri = null, Sort = 100 };
            db.AdminMenus.AddRange(dashboard, systemGroup);
            await db.SaveChangesAsync();

            db.AdminMenus.AddRange(
                new AdminMenu { ParentId = systemGroup.Id, Title = "管理员", Icon = "users", Uri = "users", Sort = 1 },
                new AdminMenu { ParentId = systemGroup.Id, Title = "角色管理", Icon = "shield", Uri = "roles", Sort = 2 },
                new AdminMenu { ParentId = systemGroup.Id, Title = "菜单管理", Icon = "list", Uri = "menus", Sort = 3 },
                new AdminMenu { ParentId = systemGroup.Id, Title = "权限管理", Icon = "key", Uri = "permissions", Sort = 4 },
                new AdminMenu { ParentId = systemGroup.Id, Title = "操作日志", Icon = "file-text", Uri = "operation-logs", Sort = 5 }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.AdminPermissions.AnyAsync())
        {
            db.AdminPermissions.AddRange(
                new AdminPermission { Name = "全部权限", Slug = "*", HttpMethod = "", HttpPath = "*" },
                new AdminPermission { Name = "仪表盘", Slug = "dashboard", HttpMethod = "GET", HttpPath = "/" }
            );
            await db.SaveChangesAsync();
        }
    }
}
