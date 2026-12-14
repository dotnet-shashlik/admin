using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public class AdminAuthService : IAdminAuthService
{
    private readonly ShashlikAdminDbContext _db;
    private readonly ShashlikAdminOptions _options;
    private readonly PasswordHasher<AdminUser> _hasher = new();

    public AdminAuthService(ShashlikAdminDbContext db, IOptions<ShashlikAdminOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public string HashPassword(AdminUser user, string plainPassword)
        => _hasher.HashPassword(user, plainPassword);

    public bool VerifyPassword(AdminUser user, string plainPassword)
    {
        if (string.IsNullOrEmpty(user.PasswordHash)) return false;
        var result = _hasher.VerifyHashedPassword(user, user.PasswordHash, plainPassword);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public async Task<(bool Success, string? Error)> SignInAsync(HttpContext httpContext, string username, string password, bool rememberMe)
    {
        var user = await _db.AdminUsers
            .Include(x => x.RoleUsers)
            .ThenInclude(x => x.Role)
            .FirstOrDefaultAsync(x => x.Username == username);

        if (user == null || !VerifyPassword(user, password))
        {
            return (false, "用户名或密码错误");
        }

        if (!user.IsEnabled)
        {
            return (false, "该账号已被禁用");
        }

        var principal = BuildPrincipal(user);

        await httpContext.SignInAsync(_options.AuthScheme, principal, new AuthenticationProperties
        {
            IsPersistent = rememberMe,
            ExpiresUtc = rememberMe ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(8)
        });

        return (true, null);
    }

    public async Task RefreshSignInAsync(HttpContext httpContext, AdminUser user)
    {
        var reloaded = await _db.AdminUsers
            .AsNoTracking()
            .Include(x => x.RoleUsers)
            .ThenInclude(x => x.Role)
            .FirstOrDefaultAsync(x => x.Id == user.Id);

        if (reloaded == null) return;

        var existingAuth = await httpContext.AuthenticateAsync(_options.AuthScheme);
        var props = existingAuth.Properties ?? new AuthenticationProperties
        {
            IsPersistent = false,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        };

        var principal = BuildPrincipal(reloaded);
        await httpContext.SignInAsync(_options.AuthScheme, principal, props);
    }

    public Task SignOutAsync(HttpContext httpContext)
        => httpContext.SignOutAsync(_options.AuthScheme);

    private ClaimsPrincipal BuildPrincipal(AdminUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ShashlikAdminConstants.DisplayNameClaimType, user.Name),
        };

        if (!string.IsNullOrWhiteSpace(user.Avatar))
        {
            claims.Add(new Claim(ShashlikAdminConstants.AvatarClaimType, user.Avatar));
        }

        foreach (var ru in user.RoleUsers)
        {
            if (ru.Role != null)
            {
                claims.Add(new Claim(ClaimTypes.Role, ru.Role.Slug));
            }
        }

        var identity = new ClaimsIdentity(claims, _options.AuthScheme);
        return new ClaimsPrincipal(identity);
    }
}
