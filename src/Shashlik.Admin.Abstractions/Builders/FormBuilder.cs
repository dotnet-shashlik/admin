using System.Linq.Expressions;
using System.Reflection;

namespace Shashlik.Admin.Builders;

public enum FormFieldType
{
    Text,
    Password,
    Textarea,
    Number,
    Decimal,
    Switch,
    Select,
    MultiSelect,
    CheckboxGroup,
    Date,
    DateTime,
    Hidden
}

public class FormFieldDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public FormFieldType FieldType { get; set; } = FormFieldType.Text;
    public PropertyInfo? Property { get; set; }
    public bool IsRequired { get; set; }
    public int? MaxLength { get; set; }
    public string? Placeholder { get; set; }
    public string? HelpText { get; set; }
    public bool IsReadOnly { get; set; }
    public bool OnlyOnCreate { get; set; }
    public bool OnlyOnEdit { get; set; }
    public string? DefaultValue { get; set; }
    public Dictionary<string, string> Options { get; set; } = new();
    public Func<IServiceProvider, Task<Dictionary<string, string>>>? AsyncOptionsProvider { get; set; }
    public Func<IServiceProvider, object, Task<string?>>? AsyncValueProvider { get; set; }

    public string? GetStringValue(object? entity)
    {
        if (entity == null || Property == null) return DefaultValue;
        var val = Property.GetValue(entity);
        if (val == null) return string.Empty;

        if (FieldType == FormFieldType.Date && val is DateTime d)
            return d.ToString("yyyy-MM-dd");
        if (FieldType == FormFieldType.DateTime && val is DateTime dt)
            return dt.ToString("yyyy-MM-ddTHH:mm");
        if (val is bool b)
            return b ? "true" : "false";

        return val.ToString();
    }
}

public class FormFieldBuilder
{
    private readonly FormFieldDefinition _def;

    internal FormFieldBuilder(FormFieldDefinition def) => _def = def;

    public FormFieldBuilder Required(bool required = true) { _def.IsRequired = required; return this; }
    public FormFieldBuilder MaxLength(int maxLength) { _def.MaxLength = maxLength; return this; }
    public FormFieldBuilder Placeholder(string text) { _def.Placeholder = text; return this; }
    public FormFieldBuilder Help(string text) { _def.HelpText = text; return this; }
    public FormFieldBuilder ReadOnly(bool readOnly = true) { _def.IsReadOnly = readOnly; return this; }
    public FormFieldBuilder OnlyOnCreate() { _def.OnlyOnCreate = true; return this; }
    public FormFieldBuilder OnlyOnEdit() { _def.OnlyOnEdit = true; return this; }
    public FormFieldBuilder Default(string value) { _def.DefaultValue = value; return this; }
    public FormFieldBuilder Options(Dictionary<string, string> options) { _def.Options = options; return this; }
    public FormFieldBuilder Options(Func<IServiceProvider, Task<Dictionary<string, string>>> provider)
    {
        _def.AsyncOptionsProvider = provider;
        return this;
    }
    public FormFieldBuilder ValueProvider(Func<IServiceProvider, object, Task<string?>> provider)
    {
        _def.AsyncValueProvider = provider;
        return this;
    }
}

public class FormBuilder<TEntity>
{
    public List<FormFieldDefinition> Fields { get; } = new();

    private FormFieldBuilder AddField<TProp>(Expression<Func<TEntity, TProp>> expr, string? label, FormFieldType type)
    {
        var prop = ExpressionHelper.GetPropertyInfo(expr);
        var def = new FormFieldDefinition
        {
            Name = prop.Name,
            Label = label ?? prop.Name,
            FieldType = type,
            Property = prop
        };
        Fields.Add(def);
        return new FormFieldBuilder(def);
    }

    private FormFieldBuilder AddVirtualField(string name, string label, FormFieldType type)
    {
        var def = new FormFieldDefinition
        {
            Name = name,
            Label = label,
            FieldType = type,
            Property = null
        };
        Fields.Add(def);
        return new FormFieldBuilder(def);
    }

    public FormFieldBuilder Text<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Text);
    public FormFieldBuilder Text(string name, string label) => AddVirtualField(name, label, FormFieldType.Text);
    public FormFieldBuilder Password<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Password);
    public FormFieldBuilder Password(string name, string label) => AddVirtualField(name, label, FormFieldType.Password);
    public FormFieldBuilder Textarea<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Textarea);
    public FormFieldBuilder Number<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Number);
    public FormFieldBuilder Decimal<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Decimal);
    public FormFieldBuilder Switch<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Switch);
    public FormFieldBuilder Select<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Select);
    public FormFieldBuilder MultiSelect<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.MultiSelect);
    public FormFieldBuilder MultiSelect(string name, string label) => AddVirtualField(name, label, FormFieldType.MultiSelect);
    public FormFieldBuilder CheckboxGroup<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.CheckboxGroup);
    public FormFieldBuilder CheckboxGroup(string name, string label) => AddVirtualField(name, label, FormFieldType.CheckboxGroup);
    public FormFieldBuilder Date<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.Date);
    public FormFieldBuilder DateTime<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null) => AddField(expr, label, FormFieldType.DateTime);
    public FormFieldBuilder Hidden<TProp>(Expression<Func<TEntity, TProp>> expr) => AddField(expr, null, FormFieldType.Hidden);
}

public class ShowBuilder<TEntity>
{
    public List<GridColumnDefinition> Fields { get; } = new();

    public GridColumnBuilder<TEntity, TProp> Field<TProp>(Expression<Func<TEntity, TProp>> expr, string? label = null)
    {
        var prop = ExpressionHelper.GetPropertyInfo(expr);
        var def = new GridColumnDefinition
        {
            Name = prop.Name,
            Label = label ?? prop.Name,
            Property = prop
        };
        Fields.Add(def);
        return new GridColumnBuilder<TEntity, TProp>(def);
    }
}
