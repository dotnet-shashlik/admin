using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Builders;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;

namespace Shashlik.Admin.Resources;

internal static class BuiltInResourceHelpers
{
    public static HashSet<int> ParseIds(Dictionary<string, string?> formValues, string key)
    {
        var result = new HashSet<int>();
        if (!formValues.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var id) && id > 0)
            {
                result.Add(id);
            }
        }
        return result;
    }

    public static void FlattenMenuTree(List<MenuTreeNode> nodes, Dictionary<string, string> target, int depth = 0)
    {
        var prefix = depth == 0 ? string.Empty : new string('\u00A0', depth * 4) + "└─ ";
        foreach (var node in nodes)
        {
            target[node.Menu.Id.ToString()] = $"{prefix}{node.Menu.Title}";
            if (node.Children.Count > 0)
            {
                FlattenMenuTree(node.Children, target, depth + 1);
            }
        }
    }
}

public class AdminUserResource : AdminResource<AdminUser>
{
    public override string Slug => "users";
    public override string Title => "管理员";
    public override string Description => "管理后台登录账号、角色分配与启用状态";

    protected override IQueryable<AdminUser> Query(DbContext db)
        => db.Set<AdminUser>().Include(x => x.RoleUsers).ThenInclude(x => x.Role);

    protected override void ConfigureGrid(GridBuilder<AdminUser> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Username, "用户名").Sortable().Searchable();
        grid.Column(x => x.Name, "姓名").Searchable();
        grid.Column(x => x.RoleUsers, "所属角色").Display(x =>
            x.RoleUsers.Count == 0
                ? "-"
                : string.Join(", ", x.RoleUsers.Select(ru => ru.Role.Name)));
        grid.Column(x => x.IsEnabled, "状态").Badge(x => x.IsEnabled ? ("正常", "success") : ("禁用", "danger"));
        grid.Column(x => x.CreatedAt, "创建时间").Sortable().Format("yyyy-MM-dd HH:mm");

        grid.Filter(f =>
        {
            f.Like(x => x.Username, "用户名");
            f.Equal(x => x.IsEnabled, "状态", new Dictionary<string, string>
            {
                ["true"] = "正常",
                ["false"] = "禁用"
            });
        });

        grid.DefaultOrderBy(x => x.Id, descending: true);
    }

    protected override void ConfigureForm(FormBuilder<AdminUser> form)
    {
        form.Text(x => x.Username, "用户名").Required().MaxLength(128).Placeholder("请输入登录用户名");
        form.Text(x => x.Name, "姓名").Required().MaxLength(128).Placeholder("请输入显示名称");
        form.Password("PlainPassword", "登录密码").Placeholder("新增必填，编辑留空则不修改").Help("密码会使用 PBKDF2 安全哈希存储");
        form.CheckboxGroup("RoleIds", "所属角色")
            .Options(async sp =>
            {
                var db = sp.GetRequiredService<ShashlikAdminDbContext>();
                var roles = await db.AdminRoles.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
                return roles.ToDictionary(r => r.Id.ToString(), r => $"{r.Name} ({r.Slug})");
            })
            .ValueProvider(async (sp, entity) =>
            {
                if (entity is not AdminUser user || user.Id <= 0) return string.Empty;
                var db = sp.GetRequiredService<ShashlikAdminDbContext>();
                var roleIds = await db.AdminRoleUsers
                    .AsNoTracking()
                    .Where(x => x.UserId == user.Id)
                    .Select(x => x.RoleId)
                    .ToListAsync();
                return string.Join(",", roleIds);
            })
            .Help("分配一个或多个角色以控制该账号可见菜单与路由权限");
        form.Switch(x => x.IsEnabled, "是否启用").Default("true");
    }

    protected override async Task<string?> OnSavingAsync(IServiceProvider sp, AdminUser entity, Dictionary<string, string?> formValues, bool isCreate)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var auth = sp.GetRequiredService<IAdminAuthService>();

        var exists = await db.AdminUsers.AnyAsync(x => x.Username == entity.Username && x.Id != entity.Id);
        if (exists)
        {
            return $"用户名 \"{entity.Username}\" 已存在";
        }

        if (!isCreate && entity.Username.Equals(ShashlikAdminConstants.DefaultAdminUsername, StringComparison.OrdinalIgnoreCase))
        {
            if (!entity.IsEnabled)
            {
                return "不能禁用默认超级管理员账号";
            }

            var superRole = await db.AdminRoles.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Slug == ShashlikAdminConstants.SuperAdminRoleSlug);
            if (superRole != null)
            {
                var selectedRoleIds = BuiltInResourceHelpers.ParseIds(formValues, "RoleIds");
                if (!selectedRoleIds.Contains(superRole.Id))
                {
                    return "不能移除默认超级管理员账号的超级管理员角色";
                }
            }
        }

        formValues.TryGetValue("PlainPassword", out var pwd);
        if (isCreate && string.IsNullOrWhiteSpace(pwd))
        {
            return "新增管理员时必须设置登录密码";
        }

        if (!string.IsNullOrWhiteSpace(pwd))
        {
            entity.PasswordHash = auth.HashPassword(entity, pwd);
        }

        return null;
    }

    protected override async Task OnSavedAsync(IServiceProvider sp, AdminUser entity, Dictionary<string, string?> formValues, bool isCreate)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var targetRoleIds = BuiltInResourceHelpers.ParseIds(formValues, "RoleIds");

        var existing = await db.AdminRoleUsers.Where(x => x.UserId == entity.Id).ToListAsync();
        var toRemove = existing.Where(x => !targetRoleIds.Contains(x.RoleId)).ToList();
        var existingIds = existing.Select(x => x.RoleId).ToHashSet();
        var toAdd = targetRoleIds
            .Where(id => !existingIds.Contains(id))
            .Select(id => new AdminRoleUser { UserId = entity.Id, RoleId = id })
            .ToList();

        if (toRemove.Count > 0) db.AdminRoleUsers.RemoveRange(toRemove);
        if (toAdd.Count > 0) db.AdminRoleUsers.AddRange(toAdd);
        if (toRemove.Count > 0 || toAdd.Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }

    protected override Task<string?> OnDeletingAsync(IServiceProvider sp, AdminUser entity)
    {
        if (entity.Username.Equals(ShashlikAdminConstants.DefaultAdminUsername, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult<string?>("不能删除默认超级管理员账号");
        }
        return Task.FromResult<string?>(null);
    }
}

public class AdminRoleResource : AdminResource<AdminRole>
{
    public override string Slug => "roles";
    public override string Title => "角色管理";
    public override string Description => "管理系统角色并分配可见菜单与路由权限";

    protected override void ConfigureGrid(GridBuilder<AdminRole> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Name, "角色名称").Searchable();
        grid.Column(x => x.Slug, "标识").Searchable().Badge(x => (x.Slug, "info"));
        grid.Column(x => x.CreatedAt, "创建时间").Sortable().Format("yyyy-MM-dd HH:mm");
        grid.DefaultOrderBy(x => x.Id, descending: false);
    }

    protected override void ConfigureForm(FormBuilder<AdminRole> form)
    {
        form.Text(x => x.Name, "角色名称").Required().MaxLength(64);
        form.Text(x => x.Slug, "角色标识").Required().MaxLength(64).Placeholder("例如：editor");

        form.CheckboxGroup("MenuIds", "分配菜单")
            .Options(async sp =>
            {
                var menuService = sp.GetRequiredService<IAdminMenuService>();
                var tree = await menuService.GetAllMenuTreeAsync();
                var dict = new Dictionary<string, string>();
                BuiltInResourceHelpers.FlattenMenuTree(tree, dict);
                return dict;
            })
            .ValueProvider(async (sp, entity) =>
            {
                if (entity is not AdminRole role || role.Id <= 0) return string.Empty;
                var db = sp.GetRequiredService<ShashlikAdminDbContext>();
                var ids = await db.AdminRoleMenus
                    .AsNoTracking()
                    .Where(x => x.RoleId == role.Id)
                    .Select(x => x.MenuId)
                    .ToListAsync();
                return string.Join(",", ids);
            })
            .Help("勾选该角色在左侧导航栏可见的菜单项（勾选子菜单会自动展示其上级分组）");

        form.CheckboxGroup("PermissionIds", "分配权限")
            .Options(async sp =>
            {
                var db = sp.GetRequiredService<ShashlikAdminDbContext>();
                var perms = await db.AdminPermissions.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
                return perms.ToDictionary(
                    p => p.Id.ToString(),
                    p =>
                    {
                        var method = string.IsNullOrWhiteSpace(p.HttpMethod) ? "ANY" : p.HttpMethod;
                        var path = string.IsNullOrWhiteSpace(p.HttpPath) ? "-" : p.HttpPath.Replace("\r", "").Replace("\n", " | ");
                        return $"{p.Name} [{method}: {path}]";
                    });
            })
            .ValueProvider(async (sp, entity) =>
            {
                if (entity is not AdminRole role || role.Id <= 0) return string.Empty;
                var db = sp.GetRequiredService<ShashlikAdminDbContext>();
                var ids = await db.AdminRolePermissions
                    .AsNoTracking()
                    .Where(x => x.RoleId == role.Id)
                    .Select(x => x.PermissionId)
                    .ToListAsync();
                return string.Join(",", ids);
            })
            .Help("勾选该角色允许访问的路由与操作权限（超级管理员默认拥有全部权限）");
    }

    protected override async Task<string?> OnSavingAsync(IServiceProvider sp, AdminRole entity, Dictionary<string, string?> formValues, bool isCreate)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var exists = await db.AdminRoles.AnyAsync(x => x.Slug == entity.Slug && x.Id != entity.Id);
        if (exists)
        {
            return $"角色标识 \"{entity.Slug}\" 已存在";
        }
        return null;
    }

    protected override async Task OnSavedAsync(IServiceProvider sp, AdminRole entity, Dictionary<string, string?> formValues, bool isCreate)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var changed = false;

        // 同步角色-菜单
        var targetMenuIds = BuiltInResourceHelpers.ParseIds(formValues, "MenuIds");
        var existingMenus = await db.AdminRoleMenus.Where(x => x.RoleId == entity.Id).ToListAsync();
        var menusToRemove = existingMenus.Where(x => !targetMenuIds.Contains(x.MenuId)).ToList();
        var existingMenuIds = existingMenus.Select(x => x.MenuId).ToHashSet();
        var menusToAdd = targetMenuIds
            .Where(id => !existingMenuIds.Contains(id))
            .Select(id => new AdminRoleMenu { RoleId = entity.Id, MenuId = id })
            .ToList();

        if (menusToRemove.Count > 0) { db.AdminRoleMenus.RemoveRange(menusToRemove); changed = true; }
        if (menusToAdd.Count > 0) { db.AdminRoleMenus.AddRange(menusToAdd); changed = true; }

        // 同步角色-权限
        var targetPermIds = BuiltInResourceHelpers.ParseIds(formValues, "PermissionIds");
        var existingPerms = await db.AdminRolePermissions.Where(x => x.RoleId == entity.Id).ToListAsync();
        var permsToRemove = existingPerms.Where(x => !targetPermIds.Contains(x.PermissionId)).ToList();
        var existingPermIds = existingPerms.Select(x => x.PermissionId).ToHashSet();
        var permsToAdd = targetPermIds
            .Where(id => !existingPermIds.Contains(id))
            .Select(id => new AdminRolePermission { RoleId = entity.Id, PermissionId = id })
            .ToList();

        if (permsToRemove.Count > 0) { db.AdminRolePermissions.RemoveRange(permsToRemove); changed = true; }
        if (permsToAdd.Count > 0) { db.AdminRolePermissions.AddRange(permsToAdd); changed = true; }

        if (changed)
        {
            await db.SaveChangesAsync();
        }
    }

    protected override Task<string?> OnDeletingAsync(IServiceProvider sp, AdminRole entity)
    {
        if (entity.Slug.Equals(ShashlikAdminConstants.SuperAdminRoleSlug, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult<string?>("不能删除内置超级管理员角色");
        }
        return Task.FromResult<string?>(null);
    }
}

public class AdminMenuResource : AdminResource<AdminMenu>
{
    public override string Slug => "menus";
    public override string Title => "菜单管理";
    public override string Description => "配置左侧导航菜单与排序";

    protected override void ConfigureGrid(GridBuilder<AdminMenu> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Title, "标题").Searchable();
        grid.Column(x => x.Icon, "图标");
        grid.Column(x => x.Uri, "路由").Searchable();
        grid.Column(x => x.ParentId, "父级ID");
        grid.Column(x => x.Sort, "排序").Sortable();
        grid.DefaultOrderBy(x => x.Sort, descending: false);
    }

    protected override void ConfigureForm(FormBuilder<AdminMenu> form)
    {
        form.Select(x => x.ParentId, "上级菜单").Options(async sp =>
        {
            var db = sp.GetRequiredService<ShashlikAdminDbContext>();
            var menus = await db.AdminMenus.AsNoTracking().OrderBy(x => x.Sort).ToListAsync();
            var dict = new Dictionary<string, string> { [""] = "（顶级菜单）" };
            foreach (var m in menus)
            {
                dict[m.Id.ToString()] = $"{m.Title} (#{m.Id})";
            }
            return dict;
        });
        form.Text(x => x.Title, "菜单标题").Required().MaxLength(64);
        form.Text(x => x.Icon, "图标名称").MaxLength(64).Placeholder("如：home, users, box, settings");
        form.Text(x => x.Uri, "链接路径").MaxLength(128).Placeholder("如：products 或留空作为分组");
        form.Number(x => x.Sort, "排序值").Default("0").Help("数值越小越靠前");
    }
}

public class AdminPermissionResource : AdminResource<AdminPermission>
{
    public override string Slug => "permissions";
    public override string Title => "权限管理";
    public override string Description => "定义后台路由与操作权限";

    protected override void ConfigureGrid(GridBuilder<AdminPermission> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Name, "权限名称").Searchable();
        grid.Column(x => x.Slug, "标识").Searchable();
        grid.Column(x => x.HttpMethod, "HTTP 方法");
        grid.Column(x => x.HttpPath, "路径规则").Searchable();
        grid.Column(x => x.CreatedAt, "创建时间").Sortable().Format("yyyy-MM-dd HH:mm");
    }

    protected override void ConfigureForm(FormBuilder<AdminPermission> form)
    {
        form.Text(x => x.Name, "权限名称").Required().MaxLength(64);
        form.Text(x => x.Slug, "标识").Required().MaxLength(64).Placeholder("如：products");
        form.Text(x => x.HttpMethod, "HTTP 方法").Placeholder("留空表示任意，如 GET,POST");
        form.Textarea(x => x.HttpPath, "路径规则")
            .Placeholder("每行一条规则，支持 * 通配符，如：\n/admin/products*")
            .Help("支持 * 通配符与多行规则，例如 /admin/products* 或 products*");
    }

    protected override async Task<string?> OnSavingAsync(IServiceProvider sp, AdminPermission entity, Dictionary<string, string?> formValues, bool isCreate)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var exists = await db.AdminPermissions.AnyAsync(x => x.Slug == entity.Slug && x.Id != entity.Id);
        if (exists)
        {
            return $"权限标识 \"{entity.Slug}\" 已存在";
        }
        return null;
    }
}

public class AdminOperationLogResource : AdminResource<AdminOperationLog>
{
    public override string Slug => "operation-logs";
    public override string Title => "操作日志";
    public override string Description => "后台写操作审计记录";
    public override bool CanCreate => false;
    public override bool CanEdit => false;

    protected override void ConfigureGrid(GridBuilder<AdminOperationLog> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Username, "操作人").Searchable();
        grid.Column(x => x.Method, "方法").Badge(x => x.Method switch
        {
            "POST" => ("POST", "primary"),
            "DELETE" => ("DELETE", "danger"),
            _ => (x.Method, "secondary")
        });
        grid.Column(x => x.Path, "请求路径").Searchable();
        grid.Column(x => x.Ip, "IP 地址");
        grid.Column(x => x.CreatedAt, "操作时间").Sortable().Format("yyyy-MM-dd HH:mm:ss");
        grid.DefaultOrderBy(x => x.Id, descending: true);
    }
}
