using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages;

public class IndexModel : PageModel
{
    private readonly ShashlikAdminOptions _options;

    public IndexModel(IOptions<ShashlikAdminOptions> options)
    {
        _options = options.Value;
    }

    public IActionResult OnGet()
    {
        if (!_options.IframeTabs.Enabled)
        {
            return Redirect($"/{_options.NormalizedPrefix}/dashboard");
        }
        return Page();
    }
}
