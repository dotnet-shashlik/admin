using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Builders;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;

namespace Shashlik.Admin.Resources;

public class AdminUserResource : AdminResource<AdminUser>
{
    public override string Slug => "users";
    public override string Title => "管理员";
    public override string Description => "管理后台登录账号与启用状态";

    protected override void ConfigureGrid(GridBuilder<AdminUser> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Username, "用户名").Sortable().Searchable();
        grid.Column(x => x.Name, "姓名").Searchable();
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
    public override string Description => "管理系统角色与标识";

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
        form.Text(x => x.Slug, "标识").Required().MaxLength(64);
        form.Text(x => x.HttpMethod, "HTTP 方法").Placeholder("留空表示任意，如 GET,POST");
        form.Text(x => x.HttpPath, "路径规则").Placeholder("如 /admin/users*");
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
