using Shashlik.Admin.Builders;
using Shashlik.Admin.Demo.Data;
using Shashlik.Admin.Resources;

namespace Shashlik.Admin.Demo.Resources;

/// <summary>
/// 业务资源示例：只需写纯 C# 配置，无需编写任何 .cshtml 文件即可自动生成列表/新增/编辑/详情页
/// </summary>
public class ProductResource : AdminResource<Product, DemoDbContext>
{
    public override string Slug => "products";
    public override string Title => "商品管理";
    public override string Description => "示例业务模块（零前端代码自动生成 CRUD）";

    private static readonly Dictionary<string, string> Categories = new()
    {
        ["数码电子"] = "数码电子",
        ["图书音像"] = "图书音像",
        ["办公用品"] = "办公用品",
        ["其他"] = "其他"
    };

    protected override void ConfigureGrid(GridBuilder<Product> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Name, "商品名称").Searchable();
        grid.Column(x => x.Category, "分类").Badge(x => (x.Category, "info"));
        grid.Column(x => x.Price, "价格").Sortable().Display(x => $"¥ {x.Price:F2}");
        grid.Column(x => x.Stock, "库存").Sortable();
        grid.Column(x => x.IsOnSale, "状态").Badge(x => x.IsOnSale ? ("上架中", "success") : ("已下架", "secondary"));
        grid.Column(x => x.CreatedAt, "创建时间").Sortable().Format("yyyy-MM-dd HH:mm");

        grid.Filter(f =>
        {
            f.Equal(x => x.Category, "分类", Categories);
            f.Equal(x => x.IsOnSale, "上架状态", new Dictionary<string, string>
            {
                ["true"] = "上架中",
                ["false"] = "已下架"
            });
        });

        grid.DefaultOrderBy(x => x.Id, descending: true);
    }

    protected override void ConfigureForm(FormBuilder<Product> form)
    {
        form.Text(x => x.Name, "商品名称").Required().MaxLength(128).Placeholder("请输入商品名称");
        form.Select(x => x.Category, "商品分类").Required().Options(Categories);
        form.Decimal(x => x.Price, "销售价格").Required().Default("0.00");
        form.Number(x => x.Stock, "库存数量").Required().Default("100");
        form.Switch(x => x.IsOnSale, "是否上架").Default("true");
        form.Textarea(x => x.Description, "商品描述").MaxLength(500);
    }
}
