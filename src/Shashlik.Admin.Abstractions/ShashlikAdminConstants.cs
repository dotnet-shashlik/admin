namespace Shashlik.Admin;

/// <summary>
/// Shashlik.Admin 公共常量定义
/// </summary>
public static class ShashlikAdminConstants
{
    public const string AreaName = "ShashlikAdmin";
    public const string DefaultAuthScheme = "ShashlikAdminCookie";
    public const string PolicyName = "ShashlikAdminPolicy";
    public const string SuperAdminRoleSlug = "administrator";
    public const string DefaultAdminUsername = "admin";
    public const string DefaultAdminPassword = "admin";
    public const string DisplayNameClaimType = "DisplayName";
    public const string AvatarClaimType = "Avatar";
    public const string MigrationsHistoryTableName = "__ShashlikAdminMigrationsHistory";
}
