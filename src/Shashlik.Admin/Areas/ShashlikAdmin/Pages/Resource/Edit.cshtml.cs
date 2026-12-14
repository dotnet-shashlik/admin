using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Shashlik.Admin.Builders;
using Shashlik.Admin.Resources;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages.Resource;

public class EditModel : PageModel
{
    private readonly AdminResourceRegistry _registry;
    private readonly ShashlikAdminOptions _options;

    public EditModel(AdminResourceRegistry registry, IOptions<ShashlikAdminOptions> options)
    {
        _registry = registry;
        _options = options.Value;
    }

    public IAdminResource AdminResource { get; private set; } = null!;
    public string RecordId { get; private set; } = string.Empty;
    public List<FormFieldDefinition> Fields { get; private set; } = new();
    public Dictionary<string, string?> Values { get; private set; } = new();
    public Dictionary<string, string> Errors { get; private set; } = new();
    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync(string resource, string id)
    {
        var res = _registry.Find(resource);
        if (res == null) return NotFound();
        if (!await res.CanEditAsync(HttpContext.RequestServices)) return Forbid();

        var entity = await res.FindByIdAsync(HttpContext.RequestServices, id);
        if (entity == null) return NotFound();

        AdminResource = res;
        RecordId = id;
        Fields = await res.GetFormFieldsAsync(HttpContext.RequestServices, isCreate: false);
        foreach (var field in Fields)
        {
            Values[field.Name] = field.AsyncValueProvider != null
                ? await field.AsyncValueProvider(HttpContext.RequestServices, entity)
                : field.GetStringValue(entity);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string resource, string id)
    {
        var res = _registry.Find(resource);
        if (res == null) return NotFound();
        if (!await res.CanEditAsync(HttpContext.RequestServices)) return Forbid();

        AdminResource = res;
        RecordId = id;
        Fields = await res.GetFormFieldsAsync(HttpContext.RequestServices, isCreate: false);

        foreach (var field in Fields)
        {
            if (field.FieldType is FormFieldType.CheckboxGroup or FormFieldType.MultiSelect)
            {
                if (Request.Form.TryGetValue(field.Name, out var multiVals))
                {
                    Values[field.Name] = string.Join(",", multiVals.Where(v => !string.IsNullOrWhiteSpace(v)));
                }
                else
                {
                    Values[field.Name] = string.Empty;
                }
            }
            else if (Request.Form.TryGetValue(field.Name, out var vals))
            {
                Values[field.Name] = vals.LastOrDefault();
            }
        }

        var result = await res.UpdateAsync(HttpContext.RequestServices, id, Values);
        if (result.Success)
        {
            if (Request.Query["_popup"] == "1")
            {
                return Content("<script>window.top.ShashlikTabs.closePopup({ refreshActiveTab: true, toastMessage: '更新成功', toastType: 'success' });</script>", "text/html");
            }
            TempData["AdminSuccess"] = "更新成功";
            var isEmbed = Request.Query["_embed"] == "1";
            return Redirect($"/{_options.NormalizedPrefix}/{res.Slug}" + (isEmbed ? "?_embed=1" : ""));
        }

        Errors = result.Errors;
        ErrorMessage = result.ErrorMessage;
        return Page();
    }
}
