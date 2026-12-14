using Microsoft.AspNetCore.Http;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public interface IAdminAuthService
{
    Task<(bool Success, string? Error)> SignInAsync(HttpContext httpContext, string username, string password, bool rememberMe);
    Task RefreshSignInAsync(HttpContext httpContext, AdminUser user);
    Task SignOutAsync(HttpContext httpContext);
    string HashPassword(AdminUser user, string plainPassword);
    bool VerifyPassword(AdminUser user, string plainPassword);
}
