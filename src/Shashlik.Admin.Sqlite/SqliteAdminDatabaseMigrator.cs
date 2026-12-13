using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Database;

namespace Shashlik.Admin.Sqlite;

public class SqliteAdminDatabaseMigrator : IAdminDatabaseMigrator
{
    private readonly SqliteAdminDbContext _db;

    public SqliteAdminDatabaseMigrator(SqliteAdminDbContext db)
    {
        _db = db;
    }

    public Task MigrateAsync(CancellationToken cancellationToken = default)
        => _db.Database.MigrateAsync(cancellationToken);
}
