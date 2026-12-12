using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public class AdminOperationLogMiddleware
{
    private readonly RequestDelegate _next;

    public AdminOperationLogMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var options = context.RequestServices.GetRequiredService<IOptions<ShashlikAdminOptions>>().Value;
        var prefix = "/" + options.NormalizedPrefix;

        await _next(context);

        if (!options.EnableOperationLog) return;

        var path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return;

        // 仅记录写操作（POST/PUT/DELETE），排除登录页和静态资源
        if (HttpMethods.IsGet(context.Request.Method) ||
            HttpMethods.IsHead(context.Request.Method) ||
            path.EndsWith("/login", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            var db = context.RequestServices.GetService<ShashlikAdminDbContext>();
            if (db == null) return;

            var userIdStr = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out var userId);

            db.AdminOperationLogs.Add(new AdminOperationLog
            {
                UserId = userId > 0 ? userId : null,
                Username = context.User.Identity?.Name,
                Path = path,
                Method = context.Request.Method,
                Ip = context.Connection.RemoteIpAddress?.ToString()
            });
            await db.SaveChangesAsync();
        }
        catch
        {
            // 日志记录失败不影响主请求
        }
    }
}
