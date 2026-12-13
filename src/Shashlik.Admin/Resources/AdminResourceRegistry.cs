namespace Shashlik.Admin.Resources;

public class AdminResourceRegistry : IAdminResourceRegistry
{
    private readonly Dictionary<string, IAdminResource> _resources;

    public AdminResourceRegistry(IEnumerable<IAdminResource> resources)
    {
        _resources = new Dictionary<string, IAdminResource>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in resources)
        {
            _resources[resource.Slug] = resource;
        }
    }

    public IAdminResource? Find(string slug)
        => _resources.TryGetValue(slug, out var res) ? res : null;

    public IReadOnlyCollection<IAdminResource> All => _resources.Values;
}
