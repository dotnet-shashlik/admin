using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public static class AdminSeeder
{
    public static async Task SeedAsync(ShashlikAdminDbContext db, IAdminAuthService authService)
    {
        AdminRole? adminRole;
        if (!await db.AdminRoles.AnyAsync())
        {
            adminRole = new AdminRole { Name = "超级管理员", Slug = ShashlikAdminConstants.SuperAdminRoleSlug };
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
        else
        {
            adminRole = await db.AdminRoles.FirstOrDefaultAsync(r => r.Slug == ShashlikAdminConstants.SuperAdminRoleSlug);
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

        var defaultPermissions = new[]
        {
            new AdminPermission { Name = "全部权限", Slug = "*", HttpMethod = "", HttpPath = "*" },
            new AdminPermission { Name = "仪表盘", Slug = "dashboard", HttpMethod = "GET", HttpPath = "/" },
            new AdminPermission { Name = "管理员管理", Slug = "users", HttpMethod = "", HttpPath = "/users*" },
            new AdminPermission { Name = "角色管理", Slug = "roles", HttpMethod = "", HttpPath = "/roles*" },
            new AdminPermission { Name = "菜单管理", Slug = "menus", HttpMethod = "", HttpPath = "/menus*" },
            new AdminPermission { Name = "权限管理", Slug = "permissions", HttpMethod = "", HttpPath = "/permissions*" },
            new AdminPermission { Name = "操作日志", Slug = "operation-logs", HttpMethod = "", HttpPath = "/operation-logs*" }
        };

        var existingSlugs = (await db.AdminPermissions.AsNoTracking().Select(p => p.Slug).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toAddPerms = defaultPermissions.Where(p => !existingSlugs.Contains(p.Slug)).ToList();
        if (toAddPerms.Count > 0)
        {
            db.AdminPermissions.AddRange(toAddPerms);
            await db.SaveChangesAsync();
        }

        // 确保超级管理员角色关联 "*" 权限（便于界面直观展示）
        if (adminRole != null)
        {
            var allPerm = await db.AdminPermissions.AsNoTracking().FirstOrDefaultAsync(p => p.Slug == "*");
            if (allPerm != null)
            {
                var bound = await db.AdminRolePermissions
                    .AnyAsync(rp => rp.RoleId == adminRole.Id && rp.PermissionId == allPerm.Id);
                if (!bound)
                {
                    db.AdminRolePermissions.Add(new AdminRolePermission
                    {
                        RoleId = adminRole.Id,
                        PermissionId = allPerm.Id
                    });
                    await db.SaveChangesAsync();
                }
            }
        }
    }
}
