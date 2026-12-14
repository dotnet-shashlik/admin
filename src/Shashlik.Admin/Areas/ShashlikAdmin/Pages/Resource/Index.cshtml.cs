using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Resources;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages.Resource;

public class IndexModel : PageModel
{
    private readonly AdminResourceRegistry _registry;
    private readonly ShashlikAdminOptions _options;

    public IndexModel(AdminResourceRegistry registry, IOptions<ShashlikAdminOptions> options)
    {
        _registry = registry;
        _options = options.Value;
    }

    public IAdminResource AdminResource { get; private set; } = null!;
    public PagedGridResult Grid { get; private set; } = null!;
    public string? Keyword { get; private set; }
    public Dictionary<string, string?> FilterValues { get; private set; } = new();
    public bool CanCreate { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanDelete { get; private set; }
    public bool CanShow { get; private set; }

    public async Task<IActionResult> OnGetAsync(string resource, int page = 1, string? keyword = null, string? sortBy = null, bool sortDesc = false)
    {
        var res = _registry.Find(resource);
        if (res == null) return NotFound();

        AdminResource = res;
        Keyword = keyword;
        CanCreate = await res.CanCreateAsync(HttpContext.RequestServices);
        CanEdit = await res.CanEditAsync(HttpContext.RequestServices);
        CanDelete = await res.CanDeleteAsync(HttpContext.RequestServices);
        CanShow = await res.CanShowAsync(HttpContext.RequestServices);

        foreach (var kv in Request.Query)
        {
            if (kv.Key.StartsWith("f_", StringComparison.OrdinalIgnoreCase))
            {
                FilterValues[kv.Key[2..]] = kv.Value.ToString();
            }
        }

        Grid = await res.QueryGridAsync(HttpContext.RequestServices, new GridQueryRequest
        {
            Page = page,
            Keyword = keyword,
            SortBy = sortBy,
            SortDesc = sortDesc,
            Filters = FilterValues
        }, _options.DefaultPageSize);

        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string resource, string id)
    {
        var res = _registry.Find(resource);
        if (res == null) return NotFound();
        if (!await res.CanDeleteAsync(HttpContext.RequestServices)) return Forbid();

        var (success, error) = await res.DeleteAsync(HttpContext.RequestServices, id);
        if (success)
        {
            TempData["AdminSuccess"] = "删除成功";
        }
        else
        {
            TempData["AdminError"] = error ?? "删除失败";
        }

        var isEmbed = Request.Query["_embed"] == "1";
        return Redirect($"/{_options.NormalizedPrefix}/{res.Slug}" + (isEmbed ? "?_embed=1" : ""));
    }
}
