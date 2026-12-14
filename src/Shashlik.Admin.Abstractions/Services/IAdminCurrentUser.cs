using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

/// <summary>
/// 当前登录后台用户上下文与代码级 RBAC 鉴权服务（Scoped，单请求内缓存）
/// </summary>
public interface IAdminCurrentUser
{
    bool IsAuthenticated { get; }
    int? UserId { get; }
    string? Username { get; }
    string? DisplayName { get; }
    string? Avatar { get; }

    Task<AdminUser?> GetUserAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminRole>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminPermission>> GetPermissionsAsync(CancellationToken cancellationToken = default);

    Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default);
    Task<bool> HasRoleAsync(string roleSlug, CancellationToken cancellationToken = default);
    Task<bool> CanAsync(string permissionSlug, CancellationToken cancellationToken = default);
    Task<bool> CanAccessRouteAsync(string httpMethod, string requestPath, CancellationToken cancellationToken = default);
}
