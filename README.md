# Shashlik.Admin

一个基于 **.NET 8 + ASP.NET Core Razor Pages (RCL) + EF Core** 的后台管理快速开发框架，灵感源自 PHP 生态的 [`z-song/laravel-admin`](https://github.com/z-song/laravel-admin) 与 [`ichynul/iframe-tabs`](https://github.com/ichynul/iframe-tabs)。

目标：让 .NET 开发者**只写少量纯 C# 代码、无需编写前端页面**，即可快速构建带多标签页、弹窗表单、RBAC 权限和 CRUD 功能的管理后台。

> ⚠️ 当前项目处于早期原型与迭代开发阶段，核心架构与基础 CRUD 引擎已跑通，完整演进计划请查看 [docs/ROADMAP.md](docs/ROADMAP.md)。

---

## 核心特性

- **单包零前端集成**：整个后台封装为一个 Razor Class Library（`Shashlik.Admin`），内嵌静态样式与脚本，无需独立前端工程、Node.js 构建或跨域配置。
- **内置多标签页（Iframe-Tabs）**：默认集成多标签页容器（标签栏滚动、右键菜单、刷新/全屏/关闭其他/全部、侧边栏折叠）以及弹窗表单（保存后自动关闭、Toast 提示并刷新列表），也可一键切换回传统整页模式。
- **声明式 CRUD 引擎**：继承 `AdminResource<TEntity>`，通过强类型 C# Fluent API 配置 `Grid`（列表/排序/搜索/筛选/标签）、`Form`（表单/校验/保存钩子）与 `Show`（详情），零 `.cshtml` 文件自动生成完整管理页。
- **内置基础后台模块**：自带 Cookie 登录鉴权、操作日志中间件，以及用自身引擎自举实现的管理员、角色、菜单、权限与操作日志管理页。

---

## 快速体验

项目内含基于 SQLite 的开箱即用演示项目 `Shashlik.Admin.Demo`：

```bash
dotnet run --project demo/Shashlik.Admin.Demo
```

启动后访问 `http://localhost:5180/admin`，默认账号密码：

- 用户名：`admin`
- 密码：`admin`

---

## 使用示例

### 1. 注册后台服务

主库 `Shashlik.Admin` 不假定具体数据库，按需引用 `Shashlik.Admin.Sqlite`、`Shashlik.Admin.MySql` 或 `Shashlik.Admin.PostgreSql` 即可：

```csharp
var connStr = builder.Configuration.GetConnectionString("Default")!;

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connStr));

builder.Services.AddShashlikAdmin(options =>
{
    options.RoutePrefix = "admin";
    options.Title = "My Admin";
    options.IframeTabs.Enabled = true;
    options.IframeTabs.ActionMode = IframeActionMode.Popup;
})
.UseSqlite(connStr)       // 或 .UseMySql(connStr) / .UsePostgreSql(connStr)
.AddResource<ProductResource>();
```

### 2. 用纯 C# 定义一个业务管理页

插件或业务模块只需引用 `Shashlik.Admin.Abstractions` 即可编写资源定义：

```csharp
public class ProductResource : AdminResource<Product, AppDbContext>
{
    public override string Slug => "products";
    public override string Title => "商品管理";

    protected override void ConfigureGrid(GridBuilder<Product> grid)
    {
        grid.Column(x => x.Id, "ID").Sortable();
        grid.Column(x => x.Name, "商品名称").Searchable();
        grid.Column(x => x.Price, "价格").Sortable().Display(x => $"¥ {x.Price:F2}");
        grid.Column(x => x.IsOnSale, "状态").Badge(x => x.IsOnSale ? ("上架中", "success") : ("已下架", "secondary"));
        grid.DefaultOrderBy(x => x.Id, descending: true);
    }

    protected override void ConfigureForm(FormBuilder<Product> form)
    {
        form.Text(x => x.Name, "商品名称").Required().MaxLength(128);
        form.Decimal(x => x.Price, "销售价格").Required();
        form.Switch(x => x.IsOnSale, "是否上架").Default("true");
    }
}
```

---

## 项目结构

```text
Shashlik.Admin/
├── src/
│   ├── Shashlik.Admin.Abstractions/  # 抽象库（接口、基类、实体模型、Builder、常量、枚举，供插件与各提供程序依赖）
│   ├── Shashlik.Admin/               # 核心 Razor Class Library（RBAC、CRUD 引擎、Iframe-Tabs UI，无特定数据库依赖）
│   ├── Shashlik.Admin.Sqlite/        # SQLite 数据库提供程序与 EF Core 迁移
│   ├── Shashlik.Admin.MySql/         # MySQL (Pomelo) 数据库提供程序与 EF Core 迁移
│   └── Shashlik.Admin.PostgreSql/    # PostgreSQL (Npgsql) 数据库提供程序与 EF Core 迁移
├── demo/Shashlik.Admin.Demo/         # SQLite 演示站点（含 ProductResource 示例）
└── docs/ROADMAP.md                   # 对标 laravel-admin 的分阶段开发计划
```

---

## 开发计划

详见 [docs/ROADMAP.md](docs/ROADMAP.md)：

- **Phase 1**：RBAC 权限闭环（角色/菜单/权限多对多分配、动态菜单过滤、路由级权限拦截、个人中心）
- **Phase 2**：Grid 增强（高级筛选、行内开关/编辑、自定义行/批量操作、CSV 导出）
- **Phase 3**：Form 增强（图片/文件上传、多选/富文本/KV、分栏与 Tab 布局、主子表关系）
- **Phase 4**：Model Tree 树形拖拽组件与 Show 关联面板
- **Phase 5**：Dashboard Widgets 小部件、自定义 Razor Page 接入与主题切换
- **Phase 6**：扩展插件机制、多语言 i18n、代码生成 CLI 与 NuGet 发布
