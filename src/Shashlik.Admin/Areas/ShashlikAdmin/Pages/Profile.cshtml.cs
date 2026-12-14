using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Models;
using Shashlik.Admin.Services;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages;

public class ProfileModel : PageModel
{
    private readonly ShashlikAdminDbContext _db;
    private readonly IAdminCurrentUser _currentUser;
    private readonly IAdminAuthService _authService;
    private readonly ShashlikAdminOptions _options;

    public ProfileModel(
        ShashlikAdminDbContext db,
        IAdminCurrentUser currentUser,
        IAdminAuthService authService,
        IOptions<ShashlikAdminOptions> options)
    {
        _db = db;
        _currentUser = currentUser;
        _authService = authService;
        _options = options.Value;
    }

    public string Username { get; private set; } = string.Empty;
    public IReadOnlyList<AdminRole> Roles { get; private set; } = Array.Empty<AdminRole>();

    [BindProperty]
    public string Name { get; set; } = string.Empty;

    [BindProperty]
    public string? Avatar { get; set; }

    [BindProperty]
    public string? CurrentPassword { get; set; }

    [BindProperty]
    public string? NewPassword { get; set; }

    [BindProperty]
    public string? ConfirmPassword { get; set; }

    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _currentUser.GetUserAsync();
        if (user == null)
        {
            return Redirect($"/{_options.NormalizedPrefix}/login");
        }

        Username = user.Username;
        Name = user.Name;
        Avatar = user.Avatar;
        Roles = await _currentUser.GetRolesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var userId = _currentUser.UserId;
        if (!userId.HasValue)
        {
            return Redirect($"/{_options.NormalizedPrefix}/login");
        }

        var user = await _db.AdminUsers.FirstOrDefaultAsync(x => x.Id == userId.Value);
        if (user == null)
        {
            return Redirect($"/{_options.NormalizedPrefix}/login");
        }

        Username = user.Username;
        Roles = await _currentUser.GetRolesAsync();

        var trimmedName = Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            ErrorMessage = "显示名称不能为空";
            return Page();
        }

        if (trimmedName.Length > 128)
        {
            ErrorMessage = "显示名称长度不能超过 128 个字符";
            return Page();
        }

        var trimmedAvatar = string.IsNullOrWhiteSpace(Avatar) ? null : Avatar.Trim();
        if (trimmedAvatar != null && trimmedAvatar.Length > 256)
        {
            ErrorMessage = "头像地址长度不能超过 256 个字符";
            return Page();
        }

        var wantsChangePassword = !string.IsNullOrEmpty(CurrentPassword)
            || !string.IsNullOrEmpty(NewPassword)
            || !string.IsNullOrEmpty(ConfirmPassword);

        if (wantsChangePassword)
        {
            if (string.IsNullOrEmpty(CurrentPassword))
            {
                ErrorMessage = "修改密码时请输入当前密码";
                return Page();
            }

            if (!_authService.VerifyPassword(user, CurrentPassword))
            {
                ErrorMessage = "当前密码不正确";
                return Page();
            }

            if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < 6)
            {
                ErrorMessage = "新密码长度不能少于 6 位";
                return Page();
            }

            if (NewPassword != ConfirmPassword)
            {
                ErrorMessage = "两次输入的新密码不一致";
                return Page();
            }

            user.PasswordHash = _authService.HashPassword(user, NewPassword);
        }

        user.Name = trimmedName;
        user.Avatar = trimmedAvatar;
        await _db.SaveChangesAsync();

        await _authService.RefreshSignInAsync(HttpContext, user);

        TempData["AdminSuccess"] = wantsChangePassword ? "个人资料与密码已更新" : "个人资料已更新";
        var isEmbed = Request.Query["_embed"] == "1";
        return Redirect($"/{_options.NormalizedPrefix}/profile" + (isEmbed ? "?_embed=1" : ""));
    }
}
