using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

    Task<PagedGridResult> QueryGridAsync(IServiceProvider sp, GridQueryRequest request, int defaultPageSize);
    Task<List<FormFieldDefinition>> GetFormFieldsAsync(IServiceProvider sp, bool isCreate);
    Task<object?> FindByIdAsync(IServiceProvider sp, string id);
    Task<List<(string Label, string Text, string? BadgeColor)>> GetDetailFieldsAsync(IServiceProvider sp, object entity);
    Task<FormSaveResult> CreateAsync(IServiceProvider sp, Dictionary<string, string?> formValues);
    Task<FormSaveResult> UpdateAsync(IServiceProvider sp, string id, Dictionary<string, string?> formValues);
    Task<(bool Success, string? Error)> DeleteAsync(IServiceProvider sp, string id);
}

public abstract class AdminResource<TEntity> : IAdminResource where TEntity : class, new()
{
    public abstract string Slug { get; }
    public abstract string Title { get; }
    public virtual string? Description => null;
    public virtual bool CanCreate => true;
    public virtual bool CanEdit => true;
    public virtual bool CanDelete => true;
    public virtual bool CanShow => true;

    protected abstract void ConfigureGrid(GridBuilder<TEntity> grid);
    protected virtual void ConfigureForm(FormBuilder<TEntity> form) { }
    protected virtual void ConfigureShow(ShowBuilder<TEntity> show) { }

    protected virtual IQueryable<TEntity> Query(ShashlikAdminDbContext db) => db.Set<TEntity>();

    protected virtual Task<string?> OnSavingAsync(IServiceProvider sp, TEntity entity, Dictionary<string, string?> formValues, bool isCreate)
        => Task.FromResult<string?>(null);

    protected virtual Task OnSavedAsync(IServiceProvider sp, TEntity entity, bool isCreate)
        => Task.CompletedTask;

    protected virtual Task<string?> OnDeletingAsync(IServiceProvider sp, TEntity entity)
        => Task.FromResult<string?>(null);

    private PropertyInfo GetKeyProperty(ShashlikAdminDbContext db)
    {
        var entityType = db.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity).Name}' is not registered in DbContext.");
        var pk = entityType.FindPrimaryKey()?.Properties.FirstOrDefault()
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity).Name}' has no primary key.");
        return pk.PropertyInfo ?? typeof(TEntity).GetProperty(pk.Name)!;
    }

    private static object? ConvertValue(string? raw, Type targetType)
    {
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (string.IsNullOrWhiteSpace(raw))
        {
            if (underlying == typeof(bool)) return false;
            return Nullable.GetUnderlyingType(targetType) != null || !targetType.IsValueType ? null : Activator.CreateInstance(targetType);
        }

        if (underlying == typeof(string)) return raw;
        if (underlying == typeof(bool))
            return raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1" || raw.Equals("on", StringComparison.OrdinalIgnoreCase);
        if (underlying.IsEnum)
            return Enum.Parse(underlying, raw, ignoreCase: true);
        if (underlying == typeof(Guid))
            return Guid.Parse(raw);

        return Convert.ChangeType(raw, underlying, CultureInfo.InvariantCulture);
    }

    public async Task<PagedGridResult> QueryGridAsync(IServiceProvider sp, GridQueryRequest request, int defaultPageSize)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var builder = new GridBuilder<TEntity>();
        ConfigureGrid(builder);

        var query = Query(db).AsNoTracking();

        // 关键词搜索（所有 Searchable 字符串列 OR 匹配）
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var searchableCols = builder.Columns
                .Where(c => c.IsSearchable && c.Property != null && c.Property.PropertyType == typeof(string))
                .ToList();

            if (searchableCols.Count > 0)
            {
                var param = Expression.Parameter(typeof(TEntity), "x");
                var keywordConst = Expression.Constant(request.Keyword.Trim());
                var containsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

                Expression? combined = null;
                foreach (var col in searchableCols)
                {
                    var propAccess = Expression.Property(param, col.Property!);
                    var notNull = Expression.NotEqual(propAccess, Expression.Constant(null, typeof(string)));
                    var contains = Expression.Call(propAccess, containsMethod, keywordConst);
                    var condition = Expression.AndAlso(notNull, contains);
                    combined = combined == null ? condition : Expression.OrElse(combined, condition);
                }

                if (combined != null)
                {
                    query = query.Where(Expression.Lambda<Func<TEntity, bool>>(combined, param));
                }
            }
        }

        // 筛选器
        foreach (var filter in builder.Filters)
        {
            if (!request.Filters.TryGetValue(filter.Name, out var rawVal) || string.IsNullOrWhiteSpace(rawVal))
                continue;

            var param = Expression.Parameter(typeof(TEntity), "x");
            var propAccess = Expression.Property(param, filter.Property);

            if (filter.Operator == FilterOperator.Like && filter.Property.PropertyType == typeof(string))
            {
                var containsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;
                var notNull = Expression.NotEqual(propAccess, Expression.Constant(null, typeof(string)));
                var contains = Expression.Call(propAccess, containsMethod, Expression.Constant(rawVal.Trim()));
                query = query.Where(Expression.Lambda<Func<TEntity, bool>>(Expression.AndAlso(notNull, contains), param));
            }
            else
            {
                try
                {
                    var typedVal = ConvertValue(rawVal, filter.Property.PropertyType);
                    var constant = Expression.Constant(typedVal, filter.Property.PropertyType);
                    var equal = Expression.Equal(propAccess, constant);
                    query = query.Where(Expression.Lambda<Func<TEntity, bool>>(equal, param));
                }
                catch
                {
                    // 忽略无法转换的筛选值
                }
            }
        }

        var totalCount = await query.CountAsync();

        // 排序
        var sortBy = !string.IsNullOrWhiteSpace(request.SortBy) ? request.SortBy : builder.DefaultSortField;
        var sortDesc = !string.IsNullOrWhiteSpace(request.SortBy) ? request.SortDesc : builder.DefaultSortDescending;

        var sortProp = !string.IsNullOrWhiteSpace(sortBy)
            ? typeof(TEntity).GetProperty(sortBy, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
            : GetKeyProperty(db);

        if (sortProp != null)
        {
            query = ApplyOrderBy(query, sortProp, sortDesc);
            sortBy = sortProp.Name;
        }

        var pageSize = request.PageSize ?? builder.PerPage ?? defaultPageSize;
        if (pageSize <= 0) pageSize = 15;
        var page = Math.Max(1, request.Page);

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var keyProp = GetKeyProperty(db);

        var rows = items.Select(entity => new GridRowItem
        {
            Key = keyProp.GetValue(entity)?.ToString() ?? string.Empty,
            Entity = entity,
            Cells = builder.Columns.Select(c => c.RenderValue(entity)).ToList()
        }).ToList();

        return new PagedGridResult
        {
            Columns = builder.Columns,
            Filters = builder.Filters,
            Rows = rows,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            SortBy = sortBy,
            SortDesc = sortDesc
        };
    }

    private static IQueryable<TEntity> ApplyOrderBy(IQueryable<TEntity> query, PropertyInfo prop, bool descending)
    {
        var param = Expression.Parameter(typeof(TEntity), "x");
        var body = Expression.Property(param, prop);
        var lambda = Expression.Lambda(body, param);
        var methodName = descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy);
        var method = typeof(Queryable).GetMethods()
            .First(m => m.Name == methodName && m.GetParameters().Length == 2)
            .MakeGenericMethod(typeof(TEntity), prop.PropertyType);
        return (IQueryable<TEntity>)method.Invoke(null, new object[] { query, lambda })!;
    }

    public async Task<List<FormFieldDefinition>> GetFormFieldsAsync(IServiceProvider sp, bool isCreate)
    {
        var builder = new FormBuilder<TEntity>();
        ConfigureForm(builder);

        var fields = builder.Fields
            .Where(f => (isCreate && !f.OnlyOnEdit) || (!isCreate && !f.OnlyOnCreate))
            .ToList();

        foreach (var field in fields)
        {
            if (field.AsyncOptionsProvider != null)
            {
                field.Options = await field.AsyncOptionsProvider(sp);
            }
        }

        return fields;
    }

    public async Task<object?> FindByIdAsync(IServiceProvider sp, string id)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var keyProp = GetKeyProperty(db);
        var typedKey = ConvertValue(id, keyProp.PropertyType);
        if (typedKey == null) return null;
        return await db.Set<TEntity>().FindAsync(typedKey);
    }

    public Task<List<(string Label, string Text, string? BadgeColor)>> GetDetailFieldsAsync(IServiceProvider sp, object entity)
    {
        var showBuilder = new ShowBuilder<TEntity>();
        ConfigureShow(showBuilder);

        List<GridColumnDefinition> defs;
        if (showBuilder.Fields.Count > 0)
        {
            defs = showBuilder.Fields;
        }
        else
        {
            var gridBuilder = new GridBuilder<TEntity>();
            ConfigureGrid(gridBuilder);
            defs = gridBuilder.Columns;
        }

        var result = defs.Select(d =>
        {
            var (text, badge) = d.RenderValue(entity);
            return (d.Label, text, badge);
        }).ToList();

        return Task.FromResult(result);
    }

    public async Task<FormSaveResult> CreateAsync(IServiceProvider sp, Dictionary<string, string?> formValues)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var entity = new TEntity();
        var fields = await GetFormFieldsAsync(sp, isCreate: true);
        var errors = BindAndValidate(entity, fields, formValues);
        if (errors.Count > 0)
        {
            return new FormSaveResult { Success = false, Errors = errors };
        }

        var hookError = await OnSavingAsync(sp, entity, formValues, isCreate: true);
        if (!string.IsNullOrEmpty(hookError))
        {
            return new FormSaveResult { Success = false, ErrorMessage = hookError };
        }

        db.Set<TEntity>().Add(entity);
        await db.SaveChangesAsync();
        await OnSavedAsync(sp, entity, isCreate: true);

        var keyProp = GetKeyProperty(db);
        return new FormSaveResult { Success = true, SavedKey = keyProp.GetValue(entity)?.ToString() };
    }

    public async Task<FormSaveResult> UpdateAsync(IServiceProvider sp, string id, Dictionary<string, string?> formValues)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var keyProp = GetKeyProperty(db);
        var typedKey = ConvertValue(id, keyProp.PropertyType);
        var entity = typedKey != null ? await db.Set<TEntity>().FindAsync(typedKey) : null;
        if (entity == null)
        {
            return new FormSaveResult { Success = false, ErrorMessage = "记录不存在" };
        }

        var fields = await GetFormFieldsAsync(sp, isCreate: false);
        var errors = BindAndValidate(entity, fields, formValues);
        if (errors.Count > 0)
        {
            return new FormSaveResult { Success = false, Errors = errors };
        }

        var hookError = await OnSavingAsync(sp, entity, formValues, isCreate: false);
        if (!string.IsNullOrEmpty(hookError))
        {
            return new FormSaveResult { Success = false, ErrorMessage = hookError };
        }

        await db.SaveChangesAsync();
        await OnSavedAsync(sp, entity, isCreate: false);

        return new FormSaveResult { Success = true, SavedKey = id };
    }

    public async Task<(bool Success, string? Error)> DeleteAsync(IServiceProvider sp, string id)
    {
        var db = sp.GetRequiredService<ShashlikAdminDbContext>();
        var keyProp = GetKeyProperty(db);
        var typedKey = ConvertValue(id, keyProp.PropertyType);
        var entity = typedKey != null ? await db.Set<TEntity>().FindAsync(typedKey) : null;
        if (entity == null)
        {
            return (false, "记录不存在");
        }

        var hookError = await OnDeletingAsync(sp, entity);
        if (!string.IsNullOrEmpty(hookError))
        {
            return (false, hookError);
        }

        db.Set<TEntity>().Remove(entity);
        await db.SaveChangesAsync();
        return (true, null);
    }

    private static Dictionary<string, string> BindAndValidate(
        TEntity entity,
        List<FormFieldDefinition> fields,
        Dictionary<string, string?> formValues)
    {
        var errors = new Dictionary<string, string>();
        foreach (var field in fields)
        {
            if (field.IsReadOnly) continue;

            formValues.TryGetValue(field.Name, out var raw);

            if (field.IsRequired && field.FieldType != FormFieldType.Switch && string.IsNullOrWhiteSpace(raw))
            {
                errors[field.Name] = $"{field.Label} 不能为空";
                continue;
            }

            if (field.MaxLength.HasValue && raw != null && raw.Length > field.MaxLength.Value)
            {
                errors[field.Name] = $"{field.Label} 长度不能超过 {field.MaxLength.Value} 个字符";
                continue;
            }

            if (field.Property != null && field.Property.CanWrite)
            {
                try
                {
                    var converted = ConvertValue(raw, field.Property.PropertyType);
                    field.Property.SetValue(entity, converted);
                }
                catch
                {
                    errors[field.Name] = $"{field.Label} 格式不正确";
                }
            }
        }

        return errors;
    }
}

public class AdminResourceRegistry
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
