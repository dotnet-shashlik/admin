using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Models;

namespace Shashlik.Admin.Services;

public class AdminCurrentUser : IAdminCurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ShashlikAdminDbContext _db;
    private readonly ShashlikAdminOptions _options;

    private bool _loaded;
    private AdminUser? _user;
    private IReadOnlyList<AdminRole> _roles = Array.Empty<AdminRole>();
    private IReadOnlyList<AdminPermission> _permissions = Array.Empty<AdminPermission>();

    public AdminCurrentUser(
        IHttpContextAccessor httpContextAccessor,
        ShashlikAdminDbContext db,
        IOptions<ShashlikAdminOptions> options)
    {
        _httpContextAccessor = httpContextAccessor;
        _db = db;
        _options = options.Value;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int? UserId
    {
        get
        {
            var raw = Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(raw, out var id) && id > 0 ? id : null;
        }
    }

    public string? Username => Principal?.Identity?.Name;

    public string? DisplayName => Principal?.FindFirstValue(ShashlikAdminConstants.DisplayNameClaimType) ?? Username;

    public string? Avatar => Principal?.FindFirstValue(ShashlikAdminConstants.AvatarClaimType);

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_loaded) return;
        _loaded = true;

        var userId = UserId;
        if (!IsAuthenticated || !userId.HasValue)
        {
            return;
        }

        _user = await _db.AdminUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == userId.Value, cancellationToken);

        if (_user == null || !_user.IsEnabled)
        {
            return;
        }

        var roleIds = await _db.AdminRoleUsers
            .AsNoTracking()
            .Where(x => x.UserId == _user.Id)
            .Select(x => x.RoleId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (roleIds.Count == 0)
        {
            return;
        }

        _roles = await _db.AdminRoles
            .AsNoTracking()
            .Where(x => roleIds.Contains(x.Id))
            .OrderBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var permIds = await _db.AdminRolePermissions
            .AsNoTracking()
            .Where(x => roleIds.Contains(x.RoleId))
            .Select(x => x.PermissionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (permIds.Count > 0)
        {
            _permissions = await _db.AdminPermissions
                .AsNoTracking()
                .Where(x => permIds.Contains(x.Id))
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken);
        }
    }

    public async Task<AdminUser?> GetUserAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        return _user;
    }

    public async Task<IReadOnlyList<AdminRole>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        return _roles;
    }

    public async Task<IReadOnlyList<AdminPermission>> GetPermissionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        return _permissions;
    }

    public async Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        if (_user == null || !_user.IsEnabled) return false;
        return _roles.Any(r => r.Slug.Equals(ShashlikAdminConstants.SuperAdminRoleSlug, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<bool> HasRoleAsync(string roleSlug, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(roleSlug)) return false;
        await EnsureLoadedAsync(cancellationToken);
        if (_user == null || !_user.IsEnabled) return false;
        return _roles.Any(r => r.Slug.Equals(roleSlug, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<bool> CanAsync(string permissionSlug, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(permissionSlug)) return false;
        await EnsureLoadedAsync(cancellationToken);
        if (_user == null || !_user.IsEnabled) return false;

        if (_roles.Any(r => r.Slug.Equals(ShashlikAdminConstants.SuperAdminRoleSlug, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return _permissions.Any(p =>
            p.Slug == "*" ||
            p.Slug.Equals(permissionSlug, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<bool> CanAccessRouteAsync(string httpMethod, string requestPath, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);
        if (_user == null || !_user.IsEnabled) return false;

        if (_roles.Any(r => r.Slug.Equals(ShashlikAdminConstants.SuperAdminRoleSlug, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var prefix = _options.NormalizedPrefix;
        foreach (var perm in _permissions)
        {
            if (AdminPermissionMatcher.IsMatch(perm, httpMethod, requestPath, prefix))
            {
                return true;
            }
        }

        return false;
    }
}
