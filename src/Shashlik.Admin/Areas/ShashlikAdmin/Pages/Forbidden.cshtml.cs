using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Shashlik.Admin.Services;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages;

public class ForbiddenModel : PageModel
{
    public string? DeniedPath { get; private set; }

    public void OnGet(string? returnUrl = null)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        DeniedPath = HttpContext.Items[AdminPermissionMiddleware.DeniedPathItemKey] as string
            ?? returnUrl;
    }
}
