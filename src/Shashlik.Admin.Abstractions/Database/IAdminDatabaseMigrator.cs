namespace Shashlik.Admin.Database;

/// <summary>
/// 数据库迁移执行器接口，由各数据库提供程序库实现
/// </summary>
public interface IAdminDatabaseMigrator
{
    Task MigrateAsync(CancellationToken cancellationToken = default);
}
