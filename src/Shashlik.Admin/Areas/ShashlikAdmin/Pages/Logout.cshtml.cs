using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Services;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages;

public class LogoutModel : PageModel
{
    private readonly IAdminAuthService _authService;
    private readonly ShashlikAdminOptions _options;

    public LogoutModel(IAdminAuthService authService, IOptions<ShashlikAdminOptions> options)
    {
        _authService = authService;
        _options = options.Value;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await _authService.SignOutAsync(HttpContext);
        return Redirect($"/{_options.NormalizedPrefix}/login");
    }
}
