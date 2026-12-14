namespace Shashlik.Admin;

public enum IframeActionMode
{
    /// <summary>在弹窗中打开新增/编辑/详情（类似 ichynul/iframe-tabs 的 layer 弹窗）</summary>
    Popup,
    /// <summary>在新标签页中打开</summary>
    NewTab,
    /// <summary>在当前标签页内直接跳转</summary>
    InPlace
}

public class IframeTabsOptions
{
    /// <summary>是否启用多标签页模式（默认 true）</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>首页标签标题</summary>
    public string HomeTitle { get; set; } = "仪表盘";

    /// <summary>首页标签图标</summary>
    public string HomeIcon { get; set; } = "home";

    /// <summary>会话过期跳转登录时，是否强制在顶层窗口跳转（避免登录页嵌套在 iframe 内）</summary>
    public bool ForceLoginInTop { get; set; } = true;

    /// <summary>表格操作（新增/编辑/详情）的默认打开方式</summary>
    public IframeActionMode ActionMode { get; set; } = IframeActionMode.Popup;

    /// <summary>弹窗默认宽度（CSS 值，如 "860px" 或 "85%"）</summary>
    public string PopupWidth { get; set; } = "820px";

    /// <summary>弹窗默认高度（CSS 值，如 "85vh"）</summary>
    public string PopupHeight { get; set; } = "82vh";
}

public class ShashlikAdminOptions
{
    public const string AreaName = ShashlikAdminConstants.AreaName;
    public const string DefaultAuthScheme = ShashlikAdminConstants.DefaultAuthScheme;

    /// <summary>后台路由前缀，默认 "admin"（对应 /admin）</summary>
    public string RoutePrefix { get; set; } = "admin";

    /// <summary>页面标题</summary>
    public string Title { get; set; } = "Shashlik Admin";

    /// <summary>侧边栏 Logo 文本</summary>
    public string LogoText { get; set; } = "Shashlik Admin";

    /// <summary>登录 Cookie 名称</summary>
    public string CookieName { get; set; } = "Shashlik.Admin.Auth";

    /// <summary>认证 Scheme 名称</summary>
    public string AuthScheme { get; set; } = DefaultAuthScheme;

    /// <summary>默认每页条数</summary>
    public int DefaultPageSize { get; set; } = 15;

    /// <summary>是否自动记录后台操作日志</summary>
    public bool EnableOperationLog { get; set; } = true;

    /// <summary>是否启用路由级 RBAC 权限拦截中间件（默认 true）</summary>
    public bool EnablePermissionCheck { get; set; } = true;

    /// <summary>额外免权限拦截的后台子路径（如 "custom-public*" 或 "/admin/custom-public*"）</summary>
    public List<string> PermissionWhitelist { get; set; } = new();

    /// <summary>多标签页（iframe-tabs）配置</summary>
    public IframeTabsOptions IframeTabs { get; set; } = new();

    public string NormalizedPrefix => RoutePrefix.Trim('/');
}
