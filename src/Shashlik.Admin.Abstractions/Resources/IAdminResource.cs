using Shashlik.Admin.Builders;

namespace Shashlik.Admin.Resources;

public class GridQueryRequest
{
    public int Page { get; set; } = 1;
    public int? PageSize { get; set; }
    public string? Keyword { get; set; }
    public string? SortBy { get; set; }
    public bool SortDesc { get; set; }
    public Dictionary<string, string?> Filters { get; set; } = new();
}

public class GridRowItem
{
    public string Key { get; set; } = string.Empty;
    public object Entity { get; set; } = null!;
    public List<(string Text, string? BadgeColor)> Cells { get; set; } = new();
}

public class PagedGridResult
{
    public List<GridColumnDefinition> Columns { get; set; } = new();
    public List<GridFilterDefinition> Filters { get; set; } = new();
    public List<GridRowItem> Rows { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 1;
    public string? SortBy { get; set; }
    public bool SortDesc { get; set; }
    public bool HasSearchableColumns => Columns.Any(c => c.IsSearchable);
}

public class FormSaveResult
{
    public bool Success { get; set; }
    public Dictionary<string, string> Errors { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public string? SavedKey { get; set; }
}

public interface IAdminResource
{
    string Slug { get; }
    string Title { get; }
    string? Description { get; }
    bool CanCreate { get; }
    bool CanEdit { get; }
    bool CanDelete { get; }
    bool CanShow { get; }

    Task<bool> CanCreateAsync(IServiceProvider sp) => Task.FromResult(CanCreate);
    Task<bool> CanEditAsync(IServiceProvider sp) => Task.FromResult(CanEdit);
    Task<bool> CanDeleteAsync(IServiceProvider sp) => Task.FromResult(CanDelete);
    Task<bool> CanShowAsync(IServiceProvider sp) => Task.FromResult(CanShow);

    Task<PagedGridResult> QueryGridAsync(IServiceProvider sp, GridQueryRequest request, int defaultPageSize);
    Task<List<FormFieldDefinition>> GetFormFieldsAsync(IServiceProvider sp, bool isCreate);
    Task<object?> FindByIdAsync(IServiceProvider sp, string id);
    Task<List<(string Label, string Text, string? BadgeColor)>> GetDetailFieldsAsync(IServiceProvider sp, object entity);
    Task<FormSaveResult> CreateAsync(IServiceProvider sp, Dictionary<string, string?> formValues);
    Task<FormSaveResult> UpdateAsync(IServiceProvider sp, string id, Dictionary<string, string?> formValues);
    Task<(bool Success, string? Error)> DeleteAsync(IServiceProvider sp, string id);
}

public interface IAdminResourceRegistry
{
    IAdminResource? Find(string slug);
    IReadOnlyCollection<IAdminResource> All { get; }
}
