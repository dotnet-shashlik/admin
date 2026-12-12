using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Resources;

namespace Shashlik.Admin.Areas.ShashlikAdmin.Pages;

public class DashboardModel : PageModel
{
    private readonly ShashlikAdminDbContext _db;
    private readonly AdminResourceRegistry _registry;

    public DashboardModel(ShashlikAdminDbContext db, AdminResourceRegistry registry)
    {
        _db = db;
        _registry = registry;
    }

    public int UserCount { get; set; }
    public int RoleCount { get; set; }
    public int LogCount { get; set; }
    public IReadOnlyCollection<IAdminResource> Resources { get; set; } = Array.Empty<IAdminResource>();

    public async Task OnGetAsync()
    {
        UserCount = await _db.AdminUsers.CountAsync();
        RoleCount = await _db.AdminRoles.CountAsync();
        LogCount = await _db.AdminOperationLogs.CountAsync();
        Resources = _registry.All;
    }
}
