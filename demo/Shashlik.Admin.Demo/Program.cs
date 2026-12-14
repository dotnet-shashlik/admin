using Microsoft.EntityFrameworkCore;
using Shashlik.Admin;
using Shashlik.Admin.Demo.Data;
using Shashlik.Admin.Demo.Resources;
using Shashlik.Admin.Models;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default") ?? "Data Source=shashlik-demo.db";

// 业务 DbContext（与 ShashlikAdminDbContext 独立解耦）
builder.Services.AddDbContext<DemoDbContext>(options =>
    options.UseSqlite(connectionString));

// 注册 Shashlik.Admin 核心服务 + SQLite 数据库提供程序 + 业务资源
builder.Services.AddShashlikAdmin(options =>
{
    options.RoutePrefix = "admin";
    options.Title = "Shashlik Admin Demo";
    options.LogoText = "Shashlik Admin";
})
.UseSqlite(connectionString)
.AddResource<ProductResource>();

var app = builder.Build();

// 执行内置后台数据库迁移与种子数据初始化（默认账号：admin / admin）
await app.SeedShashlikAdminAsync();
await SeedDemoDataAsync(app);

app.MapGet("/", () => Results.Redirect("/admin"));
app.UseShashlikAdmin();

app.Run();

static async Task SeedDemoDataAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var adminDb = scope.ServiceProvider.GetRequiredService<ShashlikAdminDbContext>();
    var demoDb = scope.ServiceProvider.GetRequiredService<DemoDbContext>();

    // 确保演示业务表存在（与 ShashlikAdminDbContext 共用同一 SQLite 文件时不冲突）
    await demoDb.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS "Products" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY AUTOINCREMENT,
            "Name" TEXT NOT NULL,
            "Category" TEXT NOT NULL,
            "Price" TEXT NOT NULL,
            "Stock" INTEGER NOT NULL,
            "IsOnSale" INTEGER NOT NULL,
            "Description" TEXT NULL,
            "CreatedAt" TEXT NOT NULL,
            "UpdatedAt" TEXT NOT NULL
        );
        """);

    if (!await adminDb.AdminMenus.AnyAsync(m => m.Uri == "products"))
    {
        adminDb.AdminMenus.Add(new AdminMenu
        {
            Title = "商品管理",
            Icon = "box",
            Uri = "products",
            Sort = 10
        });
        await adminDb.SaveChangesAsync();
    }

    if (!await adminDb.AdminPermissions.AnyAsync(p => p.Slug == "products"))
    {
        adminDb.AdminPermissions.Add(new AdminPermission
        {
            Name = "商品管理",
            Slug = "products",
            HttpMethod = "",
            HttpPath = "/admin/products*"
        });
        await adminDb.SaveChangesAsync();
    }

    if (!await demoDb.Products.AnyAsync())
    {
        demoDb.Products.AddRange(
            new Product { Name = "机械键盘 Pro", Category = "数码电子", Price = 499.00m, Stock = 80, IsOnSale = true, Description = "87 键热插拔机械键盘" },
            new Product { Name = "CLR via C#", Category = "图书音像", Price = 108.00m, Stock = 35, IsOnSale = true, Description = ".NET 开发者经典书籍" },
            new Product { Name = "人体工学支架", Category = "办公用品", Price = 159.50m, Stock = 12, IsOnSale = false, Description = "铝合金笔记本散热支架" }
        );
        await demoDb.SaveChangesAsync();
    }
}
