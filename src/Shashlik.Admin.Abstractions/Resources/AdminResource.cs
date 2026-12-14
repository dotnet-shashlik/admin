using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Builders;

namespace Shashlik.Admin.Resources;

public abstract class AdminResource<TEntity> : IAdminResource where TEntity : class, new()
{
    public abstract string Slug { get; }
    public abstract string Title { get; }
    public virtual string? Description => null;
    public virtual bool CanCreate => true;
    public virtual bool CanEdit => true;
    public virtual bool CanDelete => true;
    public virtual bool CanShow => true;

    public virtual Task<bool> CanCreateAsync(IServiceProvider sp) => Task.FromResult(CanCreate);
    public virtual Task<bool> CanEditAsync(IServiceProvider sp) => Task.FromResult(CanEdit);
    public virtual Task<bool> CanDeleteAsync(IServiceProvider sp) => Task.FromResult(CanDelete);
    public virtual Task<bool> CanShowAsync(IServiceProvider sp) => Task.FromResult(CanShow);

    protected abstract void ConfigureGrid(GridBuilder<TEntity> grid);
    protected virtual void ConfigureForm(FormBuilder<TEntity> form) { }
    protected virtual void ConfigureShow(ShowBuilder<TEntity> show) { }

    protected virtual DbContext ResolveDbContext(IServiceProvider sp)
        => sp.GetRequiredService<ShashlikAdminDbContext>();

    protected virtual IQueryable<TEntity> Query(DbContext db) => db.Set<TEntity>();

    protected virtual Task<string?> OnSavingAsync(IServiceProvider sp, TEntity entity, Dictionary<string, string?> formValues, bool isCreate)
        => Task.FromResult<string?>(null);

    protected virtual Task OnSavedAsync(IServiceProvider sp, TEntity entity, bool isCreate)
        => Task.CompletedTask;

    protected virtual Task OnSavedAsync(IServiceProvider sp, TEntity entity, Dictionary<string, string?> formValues, bool isCreate)
        => OnSavedAsync(sp, entity, isCreate);

    protected virtual Task<string?> OnDeletingAsync(IServiceProvider sp, TEntity entity)
        => Task.FromResult<string?>(null);

    private PropertyInfo GetKeyProperty(DbContext db)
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
        var db = ResolveDbContext(sp);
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
        var db = ResolveDbContext(sp);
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
        var db = ResolveDbContext(sp);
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
        await OnSavedAsync(sp, entity, formValues, isCreate: true);

        var keyProp = GetKeyProperty(db);
        return new FormSaveResult { Success = true, SavedKey = keyProp.GetValue(entity)?.ToString() };
    }

    public async Task<FormSaveResult> UpdateAsync(IServiceProvider sp, string id, Dictionary<string, string?> formValues)
    {
        var db = ResolveDbContext(sp);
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
        await OnSavedAsync(sp, entity, formValues, isCreate: false);

        return new FormSaveResult { Success = true, SavedKey = id };
    }

    public async Task<(bool Success, string? Error)> DeleteAsync(IServiceProvider sp, string id)
    {
        var db = ResolveDbContext(sp);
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

/// <summary>
/// 绑定指定业务 DbContext 的资源基类，便于业务库/插件与 ShashlikAdminDbContext 解耦
/// </summary>
public abstract class AdminResource<TEntity, TDbContext> : AdminResource<TEntity>
    where TEntity : class, new()
    where TDbContext : DbContext
{
    protected override DbContext ResolveDbContext(IServiceProvider sp)
        => sp.GetRequiredService<TDbContext>();

    protected virtual IQueryable<TEntity> Query(TDbContext db) => db.Set<TEntity>();

    protected sealed override IQueryable<TEntity> Query(DbContext db) => Query((TDbContext)db);
}
