# Shashlik.Admin 功能对标与分阶段实现计划

> 本文档对标 [`z-song/laravel-admin`](https://github.com/z-song/laravel-admin) 的完整功能体系，结合 .NET 8 + ASP.NET Core Razor Pages (RCL) + EF Core + Iframe-Tabs 架构，规划 `Shashlik.Admin` 的分阶段演进路线。

---

## 一、`laravel-admin` 核心功能全景与现状对照

| 模块 | `laravel-admin` 原版能力 | 当前 `Shashlik.Admin` 状态 |
| :--- | :--- | :--- |
| **外壳与导航** | AdminLTE 布局、侧边栏菜单、多标签页扩展 (`iframe-tabs`)、登录/注销 | **已完成基础版**：自研 Tabler 风格布局、Iframe-Tabs 多标签、弹窗表单、Cookie 登录 |
| **RBAC 权限系统** | 用户/角色/菜单/权限 CRUD、用户-角色绑定、角色-菜单/权限绑定、路由级权限拦截、元素级 `can()` 鉴权、操作日志 | **部分完成**：模型与 CRUD 已自举，缺少**多对多分配 UI、路由级权限拦截中间件、菜单按角色过滤、个人设置页** |
| **数据表格 (Grid)** | 列格式化/标签/图片/链接/拷贝/隐藏列、快捷搜索、高级筛选器（`like`/`equal`/`between`/`in`/`date`/`scope`）、行内编辑、自定义行操作、批量操作、导出 CSV/Excel、表头统计 | **已完成基础版**：基础列、Badge、Display、Sortable、Searchable、Like/Equal 筛选、分页、删除 |
| **表单构建器 (Form)** | 20+ 字段类型、文件/图片上传（含多图与预览）、多选/Checkbox/Radio、富文本/Markdown、表单分 Tab/分栏布局、字段联动、关系表单（`BelongsToMany`/`HasMany`）、保存钩子、服务端校验 | **已完成基础版**：10 种基础字段、Required/MaxLength、OnSaving/OnSaved 钩子 |
| **详情页 (Show)** | 字段分组、自定义展示、图片/标签/JSON 渲染、关联子表/关联面板 | **已完成基础版**：基础键值详情展示 |
| **树形模型 (Tree)** | 树形列表、拖拽排序与调整层级、节点快捷增删改（典型场景：菜单管理、商品分类、部门架构） | **未开始** |
| **仪表盘与小部件 (Widgets)** | InfoBox 统计卡、Box 容器、Chart 图表、Tab/Collapse 折叠面板、Alert/Callout、静态 Table、自定义仪表盘网格布局 | **已完成基础版**：基础统计卡片与资源入口表 |
| **扩展与工程化** | 扩展插件机制（类似 Composer Extension）、自定义 Razor Page 接入、命令行代码生成器、多语言国际化 (i18n)、NuGet 打包发布 | **未开始** |

---

## 二、分阶段实施计划

```mermaid
flowchart LR
    P1["Phase 1\nRBAC 权限闭环\n与个人中心"] --> P2["Phase 2\nGrid 表格增强\n筛选/行内编辑/批量/导出"]
    P2 --> P3["Phase 3\nForm 表单增强\n上传/多选/分Tab/关系"]
    P3 --> P4["Phase 4\nModel Tree 树形组件\n与 Show 关联面板"]
    P4 --> P5["Phase 5\nWidgets 仪表盘\n与自定义页面体系"]
    P5 --> P6["Phase 6\n扩展机制 / i18n\nCLI 生成器 / NuGet 发布"]
```

---

### Phase 1：RBAC 权限系统闭环（优先级：最高）

目标：让内置的用户、角色、菜单、权限真正联动起来，达到生产可用。

1. **多选与关联分配控件**
   - 在 `FormBuilder` 新增 `CheckboxGroup` / `MultiSelect` 控件，支持多对多关系读写。
   - 在 `AdminUserResource` 支持勾选分配 **角色（Roles）**。
   - 在 `AdminRoleResource` 支持勾选分配 **菜单（Menus）** 与 **权限（Permissions）**。
2. **动态菜单权限过滤**
   - `AdminMenuService` 根据当前登录用户所属角色过滤左侧菜单；超级管理员（`Slug == "administrator"`）直通显示全部菜单。
3. **路由级权限拦截中间件（`AdminPermissionMiddleware`）**
   - 按 `AdminPermission.HttpMethod` + `AdminPermission.HttpPath`（支持通配符 `*`）拦截后台请求。
   - 超级管理员默认放行；无权限返回友好的 `403` 页面（兼容 `_embed=1` 嵌套显示）。
4. **代码级权限判断 API**
   - 提供 `IAdminCurrentUser`（`IsAdministrator()`、`HasRole(slug)`、`Can(permissionSlug)`），支持在 `AdminResource` 中按权限控制 `CanCreate` / `CanEdit` / `CanDelete` 或隐藏按钮。
5. **个人设置页（`/admin/profile`）**
   - 顶栏用户菜单支持修改个人姓名、头像与登录密码。

**验收标准**：创建普通角色“商品编辑”，只勾选“商品管理”菜单和 `/admin/products*` 权限；用该账号登录后左侧仅见商品管理，直接访问 `/admin/users` 返回 403。

---

### Phase 2：Model Grid 数据表格增强

目标：补齐 `laravel-admin` 表格最常用的生产力特性。

1. **列展示增强（`GridColumnBuilder`）**
   - `.Image(width, height)`：缩略图渲染与点击放大预览
   - `.Link(urlSelector)` / `.Copyable()` / `.Limit(maxChars)` / `.Bool()` / `.Html(func)`
   - 列显隐切换器（Column Selector，持久化到 `localStorage`）
2. **高级筛选器（`GridFilterBuilder`）**
   - `Between`（数值/日期范围）、`In`（多选筛选）、`Date` / `DateTime`、`Where(Expression)` 自定义条件
   - 快捷分组标签 `Scopes`（例如商品页顶部一键切换：`全部` / `上架中` / `库存预警`）
   - 筛选面板支持展开/收起
3. **行内快捷编辑（Inline Editing）**
   - `.Switch()`：表格内直接点击开关切换布尔值（异步 `fetch` 提交，无需打开编辑页）
   - `.Editable()`：文本/数字/下拉框行内快速修改
4. **自定义行操作 & 批量操作（Actions）**
   - 抽象 `IRowAction`（行级自定义按钮，支持二次确认或表单弹窗）
   - 抽象 `IBatchAction`（表格左侧复选框全选/多选 + 批量删除、批量上架/下架）
5. **数据导出（Export）**
   - 内置免依赖 **CSV (UTF-8 BOM)** 导出（支持导出全部、当前页、选中行），并预留 `IGridExporter` 接口方便接入 MiniExcel / ClosedXML。
6. **无刷新局部更新（可选 HTMX / Fetch）**
   - 抽取 `_GridTable.cshtml`，搜索、筛选、排序、翻页仅刷新表格区域，保留页面滚动位置。

---

### Phase 3：Model Form 表单构建器与文件上传

目标：覆盖 90% 以上后台业务表单场景。

1. **丰富的表单控件**
   - `Radio`、`Checkbox`、`MultiSelect`（带搜索）、`Color`、`IconPicker`（可视化选择 `AdminIcons`）
   - `Image` / `File` / `MultipleImage`：内置本地文件上传服务 `IAdminStorageService`（可替换为 OSS/S3/MinIO），支持预览、删除与大小/后缀校验
   - `RichText` / `Markdown`（封装轻量编辑器，支持按需启用）
   - `Json` / `KeyValue`（键值对动态增删，适合系统配置类字段）
2. **表单布局能力**
   - `form.Tab("基本信息", f => ...)` 多标签页表单
   - `form.Column(6, f => ...)` 栅格分栏布局
   - `form.Divider("扩展信息")` 分组分割线
3. **服务端校验与字段联动**
   - 支持自定义校验规则 `Rule(val => ...)` 及 DataAnnotations 自动识别
   - 支持基础字段联动（如选择省份动态加载城市下拉选项）
4. **关系表单（HasMany / BelongsToMany）**
   - `form.HasMany(x => x.Items, "明细项", sub => ...)`：主子表动态增删行（如订单 + 订单明细）
   - `form.BelongsToMany(...)`：多对多关联自动同步中间表

---

### Phase 4：Model Tree 树形管理与 Show 详情增强

目标：让层级数据管理（菜单、分类、组织架构）和详情展示同样开箱即用。

1. **Model Tree 树形组件（`AdminTreeResource<TEntity>`）**
   - 约定树形接口 `IAdminTreeNode`（`Id`、`ParentId`、`Sort`、`Title`）
   - 渲染可展开/折叠的树形列表，支持**拖拽调整排序与父子层级**（一键保存树结构）
   - 直接将内置 `AdminMenuResource` 升级为树形管理页（自举验证！）
2. **Model Show 详情页增强**
   - 支持 `.Divider()`、`.Panel()` 分组、`.Image()`、`.Json()` 格式化
   - 支持嵌入关联子表 `show.Relation(x => x.Orders, "关联订单", grid => ...)`

---

### Phase 5：Dashboard 仪表盘 Widgets 与自定义页面体系

目标：支持灵活拼装数据看板与非 CRUD 定制页面。

1. **可复用 Widget 组件体系（`Shashlik.Admin.Widgets`）**
   - `InfoBox`（统计指标卡）、`CardBox`（内容容器）、`Alert`、`TabWidget`、`TableWidget`、`ChartWidget`（封装 Chart.js / ECharts 轻量适配器）
2. **可编程 Dashboard（`IDashboardProvider`）**
   - 允许业务项目通过 C# 代码注册自定义 Row/Column 网格与统计小部件，替代默认仪表盘。
3. **自定义 Razor Page 无缝接入**
   - 提供 `[AdminPage]` 特性或 `AdminPageModel` 基类，业务方只需写一个普通 Razor Page 即可自动继承 `_Layout`（自动适配 `_embed=1` 标签页与权限校验）。
4. **前端主题与体验打磨**
   - 支持亮色/暗色主题切换（CSS Variables）
   - 移动端响应式抽屉侧边栏
   - 全局快捷键支持与页签持久化（刷新浏览器可选恢复已打开标签页）

---

### Phase 6：扩展生态、国际化与工程化发布

目标：面向开源社区与多项目复用。

1. **插件/扩展机制（`IAdminExtension`）**
   - 允许第三方 NuGet 包注册自己的菜单、资源、静态资源、路由与配置（参考 `laravel-admin` Extension 机制）。
2. **多语言国际化（i18n）**
   - 基于 ASP.NET Core `IStringLocalizer` 内置简体中文（`zh-CN`）与英文（`en-US`）语言包，支持页面一键切换。
3. **开发提效工具（`dotnet-shashlik` CLI / Source Generator）**
   - 根据 EF Core 实体一键生成 `XxxResource.cs` 骨架代码。
4. **测试与 NuGet 发布**
   - 补充 `Shashlik.Admin.Tests`（xUnit + WebApplicationFactory 集成测试，覆盖 Grid 查询/排序/筛选、Form 绑定校验、RBAC 鉴权）
   - 配置 NuGet 元数据、README 文档与 GitHub Actions 自动构建发布。

---

## 三、建议的近期推进顺序

1. **先做 Phase 1**（把 RBAC 角色分配 + 权限拦截 + 菜单过滤彻底闭环，这是后台框架的底盘）；
2. **再做 Phase 2 核心项**（行内开关、批量操作、CSV 导出、日期范围筛选，业务体感提升最大）；
3. **接着做 Phase 3 的文件上传与多选 + Phase 4 的树形菜单管理**。
