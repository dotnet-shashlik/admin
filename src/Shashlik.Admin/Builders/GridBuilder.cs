using System.Linq.Expressions;
using System.Reflection;

namespace Shashlik.Admin.Builders;

internal static class ExpressionHelper
{
    public static PropertyInfo GetPropertyInfo<TEntity, TProp>(Expression<Func<TEntity, TProp>> expression)
    {
        var body = expression.Body;
        if (body is UnaryExpression { Operand: MemberExpression unaryMember })
        {
            body = unaryMember;
        }

        if (body is MemberExpression { Member: PropertyInfo propInfo })
        {
            return propInfo;
        }

        throw new ArgumentException($"Expression '{expression}' must refer to a property.", nameof(expression));
    }
}

public class GridColumnDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public PropertyInfo? Property { get; set; }
    public bool IsSortable { get; set; }
    public bool IsSearchable { get; set; }
    public string? FormatString { get; set; }
    public Func<object, string?>? CustomDisplay { get; set; }
    public Func<object, (string Text, string Color)?>? BadgeResolver { get; set; }

    public (string Text, string? BadgeColor) RenderValue(object entity)
    {
        if (BadgeResolver != null)
        {
            var badge = BadgeResolver(entity);
            if (badge.HasValue)
            {
                return (badge.Value.Text, badge.Value.Color);
            }
        }

        if (CustomDisplay != null)
        {
            return (CustomDisplay(entity) ?? string.Empty, null);
        }

        var val = Property?.GetValue(entity);
        if (val == null) return (string.Empty, null);

        if (val is bool b)
        {
            return b ? ("是", "success") : ("否", "secondary");
        }

        if (!string.IsNullOrEmpty(FormatString) && val is IFormattable formattable)
        {
            return (formattable.ToString(FormatString, null), null);
        }

        if (val is DateTime dt)
        {
            return (dt.ToString("yyyy-MM-dd HH:mm:ss"), null);
        }

        return (val.ToString() ?? string.Empty, null);
    }
}

public class GridColumnBuilder<TEntity, TProp>
{
    private readonly GridColumnDefinition _def;

    internal GridColumnBuilder(GridColumnDefinition def) => _def = def;

    public GridColumnBuilder<TEntity, TProp> Sortable(bool sortable = true)
    {
        _def.IsSortable = sortable;
        return this;
    }

    public GridColumnBuilder<TEntity, TProp> Searchable(bool searchable = true)
    {
        _def.IsSearchable = searchable;
        return this;
    }

    public GridColumnBuilder<TEntity, TProp> Format(string format)
    {
        _def.FormatString = format;
        return this;
    }

    public GridColumnBuilder<TEntity, TProp> Display(Func<TEntity, string?> formatter)
    {
        _def.CustomDisplay = obj => formatter((TEntity)obj);
        return this;
    }

    public GridColumnBuilder<TEntity, TProp> Badge(Func<TEntity, (string Text, string Color)?> resolver)
    {
        _def.BadgeResolver = obj => resolver((TEntity)obj);
        return this;
    }

    public GridColumnBuilder<TEntity, TProp> Badge<TKey>(Dictionary<TKey, (string Text, string Color)> map)
        where TKey : notnull
    {
        _def.BadgeResolver = obj =>
        {
            var val = _def.Property?.GetValue(obj);
            if (val is TKey typed && map.TryGetValue(typed, out var badge))
            {
                return badge;
            }
            return null;
        };
        return this;
    }
}

public enum FilterOperator
{
    Equal,
    Like
}

public class GridFilterDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public PropertyInfo Property { get; set; } = null!;
    public FilterOperator Operator { get; set; } = FilterOperator.Equal;
    public Dictionary<string, string>? Options { get; set; }
}

public class GridFilterBuilder<TEntity>
{
    internal List<GridFilterDefinition> Filters { get; } = new();

    public GridFilterBuilder<TEntity> Like<TProp>(Expression<Func<TEntity, TProp>> expr, string label)
    {
        var prop = ExpressionHelper.GetPropertyInfo(expr);
        Filters.Add(new GridFilterDefinition
        {
            Name = prop.Name,
            Label = label,
            Property = prop,
            Operator = FilterOperator.Like
        });
        return this;
    }

    public GridFilterBuilder<TEntity> Equal<TProp>(Expression<Func<TEntity, TProp>> expr, string label, Dictionary<string, string>? options = null)
    {
        var prop = ExpressionHelper.GetPropertyInfo(expr);
        Filters.Add(new GridFilterDefinition
        {
            Name = prop.Name,
            Label = label,
            Property = prop,
            Operator = FilterOperator.Equal,
            Options = options
        });
        return this;
    }
}

public class GridBuilder<TEntity>
{
    public List<GridColumnDefinition> Columns { get; } = new();
    public List<GridFilterDefinition> Filters { get; } = new();
    public string? DefaultSortField { get; private set; }
    public bool DefaultSortDescending { get; private set; } = true;
    public int? PerPage { get; private set; }

    public GridColumnBuilder<TEntity, TProp> Column<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null)
    {
        var prop = ExpressionHelper.GetPropertyInfo(expr);
        var def = new GridColumnDefinition
        {
            Name = prop.Name,
            Label = label ?? prop.Name,
            Property = prop
        };
        Columns.Add(def);
        return new GridColumnBuilder<TEntity, TProp>(def);
    }

    public GridBuilder<TEntity> Filter(Action<GridFilterBuilder<TEntity>> configure)
    {
        var builder = new GridFilterBuilder<TEntity>();
        configure(builder);
        Filters.AddRange(builder.Filters);
        return this;
    }

    public GridBuilder<TEntity> DefaultOrderBy<TProp>(Expression<Func<TEntity, TProp>> expr, bool descending = true)
    {
        var prop = ExpressionHelper.GetPropertyInfo(expr);
        DefaultSortField = prop.Name;
        DefaultSortDescending = descending;
        return this;
    }

    public GridBuilder<TEntity> PageSize(int size)
    {
        PerPage = size;
        return this;
    }
}
