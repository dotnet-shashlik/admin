using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Resources;
using Shashlik.Admin.Services;

namespace Shashlik.Admin;

public static class ShashlikAdminExtensions
{
    public const string PolicyName = "ShashlikAdminPolicy";

    public static IServiceCollection AddShashlikAdmin<TContext>(
        this IServiceCollection services,
        Action<ShashlikAdminOptions>? configure = null)
        where TContext : ShashlikAdminDbContext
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
            o.IframeTabs = opts.IframeTabs;
        });

        services.AddScoped<ShashlikAdminDbContext>(sp => sp.GetRequiredService<TContext>());
        services.AddScoped<IAdminAuthService, AdminAuthService>();
        services.AddScoped<IAdminMenuService, AdminMenuService>();

        // 内置自举资源
        services.AddSingleton<IAdminResource, AdminUserResource>();
        services.AddSingleton<IAdminResource, AdminRoleResource>();
        services.AddSingleton<IAdminResource, AdminMenuResource>();
        services.AddSingleton<IAdminResource, AdminPermissionResource>();
        services.AddSingleton<IAdminResource, AdminOperationLogResource>();
        services.AddSingleton<AdminResourceRegistry>();

        services.AddAuthentication(options =>
        {
            options.DefaultScheme = opts.AuthScheme;
        }).AddCookie(opts.AuthScheme, cookie =>
        {
            cookie.Cookie.Name = opts.CookieName;
            cookie.LoginPath = $"/{opts.NormalizedPrefix}/login";
            cookie.LogoutPath = $"/{opts.NormalizedPrefix}/logout";
            cookie.AccessDeniedPath = $"/{opts.NormalizedPrefix}/login";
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
            razorOptions.Conventions.AuthorizeAreaFolder(ShashlikAdminOptions.AreaName, "/", PolicyName);
            razorOptions.Conventions.AllowAnonymousToAreaPage(ShashlikAdminOptions.AreaName, "/Login");
            razorOptions.Conventions.AddAreaFolderRouteModelConvention(
                ShashlikAdminOptions.AreaName,
                "/",
                model => RewriteAdminRoutes(model, opts.NormalizedPrefix));
        });

        return services;
    }

    public static IServiceCollection AddAdminResource<TResource>(this IServiceCollection services)
        where TResource : class, IAdminResource
    {
        services.AddSingleton<IAdminResource, TResource>();
        return services;
    }

    public static WebApplication UseShashlikAdmin(this WebApplication app)
    {
        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<AdminOperationLogMiddleware>();
        app.MapRazorPages();
        return app;
    }

    public static async Task SeedShashlikAdminAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShashlikAdminDbContext>();
        await db.Database.EnsureCreatedAsync();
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
