using Microsoft.EntityFrameworkCore;
using Shashlik.Admin;
using Shashlik.Admin.Demo.Data;
using Shashlik.Admin.Demo.Resources;
using Shashlik.Admin.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<DemoDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=shashlik-demo.db"));

builder.Services.AddShashlikAdmin<DemoDbContext>(options =>
{
    options.RoutePrefix = "admin";
    options.Title = "Shashlik Admin Demo";
    options.LogoText = "Shashlik Admin";
});

// 注册业务资源
builder.Services.AddAdminResource<ProductResource>();

var app = builder.Build();

// 初始化数据库与种子数据（默认账号：admin / admin）
await app.SeedShashlikAdminAsync();
await SeedDemoDataAsync(app);

app.MapGet("/", () => Results.Redirect("/admin"));
app.UseShashlikAdmin();

app.Run();

static async Task SeedDemoDataAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DemoDbContext>();

    if (!await db.AdminMenus.AnyAsync(m => m.Uri == "products"))
    {
        db.AdminMenus.Add(new AdminMenu
        {
            Title = "商品管理",
            Icon = "box",
            Uri = "products",
            Sort = 10
        });
        await db.SaveChangesAsync();
    }

    if (!await db.Products.AnyAsync())
    {
        db.Products.AddRange(
            new Product { Name = "机械键盘 Pro", Category = "数码电子", Price = 499.00m, Stock = 80, IsOnSale = true, Description = "87 键热插拔机械键盘" },
            new Product { Name = "CLR via C#", Category = "图书音像", Price = 108.00m, Stock = 35, IsOnSale = true, Description = ".NET 开发者经典书籍" },
            new Product { Name = "人体工学支架", Category = "办公用品", Price = 159.50m, Stock = 12, IsOnSale = false, Description = "铝合金笔记本散热支架" }
        );
        await db.SaveChangesAsync();
    }
}
