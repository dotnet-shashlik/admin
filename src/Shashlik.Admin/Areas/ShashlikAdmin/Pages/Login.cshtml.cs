using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Services;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages;

public class LoginModel : PageModel
{
    private readonly IAdminAuthService _authService;
    private readonly ShashlikAdminOptions _options;

    public LoginModel(IAdminAuthService authService, IOptions<ShashlikAdminOptions> options)
    {
        _authService = authService;
        _options = options.Value;
    }

    [BindProperty]
    public string Username { get; set; } = string.Empty;

    [BindProperty]
    public string Password { get; set; } = string.Empty;

    [BindProperty]
    public bool RememberMe { get; set; }

    public string? ErrorMessage { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return Redirect("/" + _options.NormalizedPrefix);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        var (success, error) = await _authService.SignInAsync(HttpContext, Username.Trim(), Password, RememberMe);
        if (!success)
        {
            ErrorMessage = error;
            return Page();
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return Redirect("/" + _options.NormalizedPrefix);
    }
}
