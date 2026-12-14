using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;
using Xunit;

namespace Shashlik.Admin.Tests;

public class AdminPermissionMiddlewareTests
{
    private static HttpContext BuildContext(AdminTestHarness harness, IServiceScope scope, string method, string path, AdminUser? user)
    {
        var ctx = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider
        };
        ctx.Request.Method = method;
        ctx.Request.Path = path;

        if (user != null)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.Username),
                new(ShashlikAdminConstants.DisplayNameClaimType, user.Name)
            };
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(claims, harness.Options.AuthScheme));
        }

        harness.HttpContextAccessor.HttpContext = ctx;
        return ctx;
    }

    [Fact]
    public async Task NonAdminRoute_PassesThroughDirectly()
    {
        using var harness = new AdminTestHarness();
        using var scope = harness.Services.CreateScope();
        var called = false;
        var mw = new AdminPermissionMiddleware(_ => { called = true; return Task.CompletedTask; });

        var ctx = BuildContext(harness, scope, "GET", "/api/public", null);
        await mw.InvokeAsync(ctx);

        Assert.True(called);
    }

    [Fact]
    public async Task WhitelistedRoutes_PassThroughForNormalUser()
    {
        using var harness = new AdminTestHarness(opt => opt.PermissionWhitelist.Add("/custom-open*"));
        var user = new AdminUser { Username = "plain", Name = "普通人", PasswordHash = "x", IsEnabled = true };
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        foreach (var path in new[] { "/admin", "/admin/dashboard", "/admin/profile", "/admin/forbidden", "/admin/custom-open/info" })
        {
            using var scope = harness.Services.CreateScope();
            var called = false;
            var mw = new AdminPermissionMiddleware(_ => { called = true; return Task.CompletedTask; });

            var ctx = BuildContext(harness, scope, "GET", path, user);
            await mw.InvokeAsync(ctx);

            Assert.True(called, $"Expected whitelist route '{path}' to pass through");
            Assert.Equal(StatusCodes.Status200OK, ctx.Response.StatusCode);
        }
    }

    [Fact]
    public async Task NormalUser_DeniedRoute_Returns403AndSetsDeniedPath()
    {
        using var harness = new AdminTestHarness();
        var role = new AdminRole { Name = "商品编辑", Slug = "editor" };
        var perm = new AdminPermission { Name = "商品管理", Slug = "products", HttpPath = "/admin/products*" };
        var user = new AdminUser { Username = "editor01", Name = "编辑", PasswordHash = "x", IsEnabled = true };
        harness.Db.AdminRoles.Add(role);
        harness.Db.AdminPermissions.Add(perm);
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        harness.Db.AdminRoleUsers.Add(new AdminRoleUser { RoleId = role.Id, UserId = user.Id });
        harness.Db.AdminRolePermissions.Add(new AdminRolePermission { RoleId = role.Id, PermissionId = perm.Id });
        await harness.Db.SaveChangesAsync();

        // 允许的路径放行
        using (var scope = harness.Services.CreateScope())
        {
            var called = false;
            var mw = new AdminPermissionMiddleware(_ => { called = true; return Task.CompletedTask; });
            var ctx = BuildContext(harness, scope, "GET", "/admin/products/edit/1", user);
            await mw.InvokeAsync(ctx);

            Assert.True(called);
            Assert.Equal(StatusCodes.Status200OK, ctx.Response.StatusCode);
        }

        // 未授权路径返回 403 且不调用 next
        using (var scope = harness.Services.CreateScope())
        {
            var called = false;
            var mw = new AdminPermissionMiddleware(_ => { called = true; return Task.CompletedTask; });
            var ctx = BuildContext(harness, scope, "GET", "/admin/users", user);
            await mw.InvokeAsync(ctx);

            Assert.False(called);
            Assert.Equal(StatusCodes.Status403Forbidden, ctx.Response.StatusCode);
            Assert.Equal("/admin/users", ctx.Items[AdminPermissionMiddleware.DeniedPathItemKey]);
        }
    }

    [Fact]
    public async Task PermissionCheckDisabled_AllowsAllAuthenticatedRequests()
    {
        using var harness = new AdminTestHarness(opt => opt.EnablePermissionCheck = false);
        var user = new AdminUser { Username = "plain", Name = "普通人", PasswordHash = "x", IsEnabled = true };
        harness.Db.AdminUsers.Add(user);
        await harness.Db.SaveChangesAsync();

        using var scope = harness.Services.CreateScope();
        var called = false;
        var mw = new AdminPermissionMiddleware(_ => { called = true; return Task.CompletedTask; });
        var ctx = BuildContext(harness, scope, "GET", "/admin/users", user);
        await mw.InvokeAsync(ctx);

        Assert.True(called);
    }
}
