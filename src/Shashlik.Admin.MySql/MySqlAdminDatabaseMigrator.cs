using Microsoft.EntityFrameworkCore;
using Shashlik.Admin.Database;

namespace Shashlik.Admin.MySql;

public class MySqlAdminDatabaseMigrator : IAdminDatabaseMigrator
{
    private readonly MySqlAdminDbContext _db;

    public MySqlAdminDatabaseMigrator(MySqlAdminDbContext db)
    {
        _db = db;
    }

    public Task MigrateAsync(CancellationToken cancellationToken = default)
        => _db.Database.MigrateAsync(cancellationToken);
}
