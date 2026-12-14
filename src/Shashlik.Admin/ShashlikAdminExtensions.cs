using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Database;
using Shashlik.Admin.Resources;
using Shashlik.Admin.Services;

namespace Shashlik.Admin;

internal sealed class ShashlikAdminBuilder : IShashlikAdminBuilder
{
    public ShashlikAdminBuilder(IServiceCollection services, ShashlikAdminOptions options)
    {
        Services = services;
        Options = options;
    }

    public IServiceCollection Services { get; }
    public ShashlikAdminOptions Options { get; }
}

public static class ShashlikAdminExtensions
{
    public const string PolicyName = ShashlikAdminConstants.PolicyName;

    /// <summary>
    /// 注册 Shashlik.Admin 核心服务（不假定任何具体数据库提供程序，请配合 UseSqlite / UseMySql / UsePostgreSql 等扩展使用）
    /// </summary>
    public static IShashlikAdminBuilder AddShashlikAdmin(
        this IServiceCollection services,
        Action<ShashlikAdminOptions>? configure = null)
    {
        var opts = new ShashlikAdminOptions();
        configure?.Invoke(opts);

        services.Configure<ShashlikAdminOptions>(o =>
        {
            o.RoutePrefix = opts.RoutePrefix;
            o.Title = opts.Title;
            o.LogoText = opts.LogoText;
            o.CookieName = opts.CookieName;
            o.AuthScheme = opts.AuthScheme;
            o.DefaultPageSize = opts.DefaultPageSize;
            o.EnableOperationLog = opts.EnableOperationLog;
            o.EnablePermissionCheck = opts.EnablePermissionCheck;
            o.PermissionWhitelist = opts.PermissionWhitelist;
            o.IframeTabs = opts.IframeTabs;
        });

        services.AddHttpContextAccessor();
        services.TryAddScoped<IAdminCurrentUser, AdminCurrentUser>();
        services.TryAddScoped<IAdminAuthService, AdminAuthService>();
        services.TryAddScoped<IAdminMenuService, AdminMenuService>();

        // 内置自举资源
        services.AddSingleton<IAdminResource, AdminUserResource>();
        services.AddSingleton<IAdminResource, AdminRoleResource>();
        services.AddSingleton<IAdminResource, AdminMenuResource>();
        services.AddSingleton<IAdminResource, AdminPermissionResource>();
        services.AddSingleton<IAdminResource, AdminOperationLogResource>();
        services.TryAddSingleton<AdminResourceRegistry>();
        services.TryAddSingleton<IAdminResourceRegistry>(sp => sp.GetRequiredService<AdminResourceRegistry>());

        services.AddAuthentication(options =>
        {
            options.DefaultScheme = opts.AuthScheme;
        }).AddCookie(opts.AuthScheme, cookie =>
        {
            cookie.Cookie.Name = opts.CookieName;
            cookie.LoginPath = $"/{opts.NormalizedPrefix}/login";
            cookie.LogoutPath = $"/{opts.NormalizedPrefix}/logout";
            cookie.AccessDeniedPath = $"/{opts.NormalizedPrefix}/forbidden";
            cookie.SlidingExpiration = true;
        });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                policy.AddAuthenticationSchemes(opts.AuthScheme);
                policy.RequireAuthenticatedUser();
            });
        });

        services.AddRazorPages(razorOptions =>
        {
            razorOptions.Conventions.AuthorizeAreaFolder(ShashlikAdminConstants.AreaName, "/", PolicyName);
            razorOptions.Conventions.AllowAnonymousToAreaPage(ShashlikAdminConstants.AreaName, "/Login");
            razorOptions.Conventions.AddAreaFolderRouteModelConvention(
                ShashlikAdminConstants.AreaName,
                "/",
                model => RewriteAdminRoutes(model, opts.NormalizedPrefix));
        });

        return new ShashlikAdminBuilder(services, opts);
    }

    /// <summary>
    /// 注册 Shashlik.Admin 并绑定自定义继承自 ShashlikAdminDbContext 的上下文
    /// </summary>
    public static IShashlikAdminBuilder AddShashlikAdmin<TContext>(
        this IServiceCollection services,
        Action<ShashlikAdminOptions>? configure = null)
        where TContext : ShashlikAdminDbContext
    {
        var builder = services.AddShashlikAdmin(configure);
        services.AddScoped<ShashlikAdminDbContext>(sp => sp.GetRequiredService<TContext>());
        return builder;
    }

    public static WebApplication UseShashlikAdmin(this WebApplication app)
    {
        app.UseStaticFiles();
        app.Use(async (context, next) =>
        {
            await next();
            if (context.Response.StatusCode == StatusCodes.Status403Forbidden
                && !context.Response.HasStarted
                && context.Items.ContainsKey(AdminPermissionMiddleware.DeniedPathItemKey)
                && !context.Items.ContainsKey(AdminPermissionMiddleware.ReExecuteFlagKey))
            {
                context.Items[AdminPermissionMiddleware.ReExecuteFlagKey] = true;
                var opts = context.RequestServices.GetRequiredService<IOptions<ShashlikAdminOptions>>().Value;
                context.SetEndpoint(null);
                context.Request.Method = HttpMethods.Get;
                context.Request.Path = $"/{opts.NormalizedPrefix}/forbidden";
                await next();
            }
        });
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<AdminPermissionMiddleware>();
        app.UseMiddleware<AdminOperationLogMiddleware>();
        app.MapRazorPages();
        return app;
    }

    /// <summary>
    /// 执行数据库迁移（由已注册的数据库提供程序库实现）并初始化默认种子数据
    /// </summary>
    public static async Task SeedShashlikAdminAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        using var scope = app.Services.CreateScope();
        var migrator = scope.ServiceProvider.GetService<IAdminDatabaseMigrator>();
        var db = scope.ServiceProvider.GetRequiredService<ShashlikAdminDbContext>();

        if (migrator != null)
        {
            await migrator.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        var auth = scope.ServiceProvider.GetRequiredService<IAdminAuthService>();
        await AdminSeeder.SeedAsync(db, auth);
    }

    private static void RewriteAdminRoutes(PageRouteModel model, string prefix)
    {
        var routeMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["/Index"] = prefix,
            ["/Dashboard"] = $"{prefix}/dashboard",
            ["/Login"] = $"{prefix}/login",
            ["/Logout"] = $"{prefix}/logout",
            ["/Forbidden"] = $"{prefix}/forbidden",
            ["/Profile"] = $"{prefix}/profile",
            ["/Resource/Index"] = $"{prefix}/{{resource}}",
            ["/Resource/Create"] = $"{prefix}/{{resource}}/create",
            ["/Resource/Edit"] = $"{prefix}/{{resource}}/edit/{{id}}",
            ["/Resource/Detail"] = $"{prefix}/{{resource}}/detail/{{id}}"
        };

        if (!routeMap.TryGetValue(model.ViewEnginePath, out var newTemplate))
        {
            return;
        }

        model.Selectors.Clear();
        model.Selectors.Add(new SelectorModel
        {
            AttributeRouteModel = new AttributeRouteModel
            {
                Template = newTemplate
            }
        });
    }
}
