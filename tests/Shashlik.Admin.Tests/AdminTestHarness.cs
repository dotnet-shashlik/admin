using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;
using Shashlik.Admin.Sqlite;

namespace Shashlik.Admin.Tests;

internal sealed class AdminTestHarness : IDisposable
{
    private readonly SqliteConnection _connection;
    public ServiceProvider Services { get; }
    public SqliteAdminDbContext Db { get; }
    public ShashlikAdminOptions Options { get; }
    public HttpContextAccessor HttpContextAccessor { get; }

    public AdminTestHarness(Action<ShashlikAdminOptions>? configure = null)
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        Options = new ShashlikAdminOptions();
        configure?.Invoke(Options);

        HttpContextAccessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext()
        };

        var sc = new ServiceCollection();
        sc.AddSingleton<IOptions<ShashlikAdminOptions>>(Microsoft.Extensions.Options.Options.Create(Options));
        sc.AddSingleton<IHttpContextAccessor>(HttpContextAccessor);
        sc.AddDbContext<SqliteAdminDbContext>(opt => opt.UseSqlite(_connection));
        sc.AddScoped<ShashlikAdminDbContext>(sp => sp.GetRequiredService<SqliteAdminDbContext>());
        sc.AddScoped<IAdminAuthService, AdminAuthService>();
        sc.AddScoped<IAdminCurrentUser, AdminCurrentUser>();
        sc.AddScoped<IAdminMenuService, AdminMenuService>();

        Services = sc.BuildServiceProvider();
        Db = Services.GetRequiredService<SqliteAdminDbContext>();
        Db.Database.EnsureCreated();
    }

    public void SetCurrentUser(AdminUser? user)
    {
        var ctx = new DefaultHttpContext();
        if (user != null)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.Username),
                new(ShashlikAdminConstants.DisplayNameClaimType, user.Name)
            };
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims, Options.AuthScheme));
        }
        HttpContextAccessor.HttpContext = ctx;
    }

    public IServiceScope CreateScopeWithUser(AdminUser? user)
    {
        SetCurrentUser(user);
        return Services.CreateScope();
    }

    public void Dispose()
    {
        Services.Dispose();
        _connection.Dispose();
    }
}
