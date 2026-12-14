using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Shashlik.Admin.Services;

/// <summary>
/// 后台路由级 RBAC 权限拦截中间件
/// </summary>
public class AdminPermissionMiddleware
{
    public const string DeniedPathItemKey = "ShashlikAdmin.DeniedPath";
    public const string ReExecuteFlagKey = "ShashlikAdmin.ReExecutingForbidden";

    private static readonly string[] BuiltInWhitelistSuffixes =
    {
        "/",
        "/dashboard",
        "/profile",
        "/forbidden",
        "/login",
        "/logout"
    };

    private readonly RequestDelegate _next;

    public AdminPermissionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<ShashlikAdminOptions>>().Value;
        if (!options.EnablePermissionCheck)
        {
            await _next(context);
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        var normalizedPrefix = options.NormalizedPrefix;
        var prefixPath = "/" + normalizedPrefix;

        // 仅拦截后台路由前缀下的请求
        var isAdminRoute = path.Equals(prefixPath, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(prefixPath + "/", StringComparison.OrdinalIgnoreCase);

        if (!isAdminRoute)
        {
            await _next(context);
            return;
        }

        // 未认证请求交由 Razor Pages AuthorizeAreaFolder 处理（跳转登录页）
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        var relPath = AdminPermissionMatcher.NormalizePath(path, normalizedPrefix);

        // 登录/登出/403 始终放行，避免循环重定向
        if (relPath.Equals("/login", StringComparison.OrdinalIgnoreCase)
            || relPath.Equals("/logout", StringComparison.OrdinalIgnoreCase)
            || relPath.Equals("/forbidden", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var currentUser = context.RequestServices.GetRequiredService<IAdminCurrentUser>();
        var user = await currentUser.GetUserAsync(context.RequestAborted);

        // 若账号已被删除或禁用，立即登出并跳转登录页
        if (user == null || !user.IsEnabled)
        {
            var auth = context.RequestServices.GetRequiredService<IAdminAuthService>();
            await auth.SignOutAsync(context);
            context.Response.Redirect($"{prefixPath}/login");
            return;
        }

        // 内置默认白名单（外壳首页、仪表盘、个人设置等）
        if (IsWhitelisted(relPath, options))
        {
            await _next(context);
            return;
        }

        // 校验角色权限（超管在 CanAccessRouteAsync 内自动放行）
        if (await currentUser.CanAccessRouteAsync(context.Request.Method, path, context.RequestAborted))
        {
            await _next(context);
            return;
        }

        // 拒绝访问：标记路径并返回 403，由管道前端的 ReExecute 中间件渲染友好 403 页
        context.Items[DeniedPathItemKey] = path;
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
    }

    private static bool IsWhitelisted(string relPath, ShashlikAdminOptions options)
    {
        foreach (var suffix in BuiltInWhitelistSuffixes)
        {
            if (relPath.Equals(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var customRule in options.PermissionWhitelist)
        {
            if (!string.IsNullOrWhiteSpace(customRule)
                && AdminPermissionMatcher.IsPathRuleMatch(customRule, relPath, options.NormalizedPrefix))
            {
                return true;
            }
        }

        return false;
    }
}
