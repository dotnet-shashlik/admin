using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Shashlik.Admin.Resources;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages.Resource;

public class DetailModel : PageModel
{
    private readonly AdminResourceRegistry _registry;

    public DetailModel(AdminResourceRegistry registry)
    {
        _registry = registry;
    }

    public IAdminResource AdminResource { get; private set; } = null!;
    public string RecordId { get; private set; } = string.Empty;
    public List<(string Label, string Text, string? BadgeColor)> DetailFields { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(string resource, string id)
    {
        var res = _registry.Find(resource);
        if (res == null) return NotFound();
        if (!await res.CanShowAsync(HttpContext.RequestServices)) return Forbid();

        var entity = await res.FindByIdAsync(HttpContext.RequestServices, id);
        if (entity == null) return NotFound();

        AdminResource = res;
        RecordId = id;
        DetailFields = await res.GetDetailFieldsAsync(HttpContext.RequestServices, entity);
        return Page();
    }
}
