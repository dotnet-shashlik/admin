using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Database;

namespace Shashlik.Admin.PostgreSql;

public class PostgreSqlAdminDatabaseMigrator : IAdminDatabaseMigrator
{
    private readonly PostgreSqlAdminDbContext _db;

    public PostgreSqlAdminDatabaseMigrator(PostgreSqlAdminDbContext db)
    {
        _db = db;
    }

    public Task MigrateAsync(CancellationToken cancellationToken = default)
        => _db.Database.MigrateAsync(cancellationToken);
}
