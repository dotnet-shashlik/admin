using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Shashlik.Admin.Sqlite;

public class SqliteAdminDbContextDesignTimeFactory : IDesignTimeDbContextFactory<SqliteAdminDbContext>
{
    public SqliteAdminDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SqliteAdminDbContext>();
        optionsBuilder.UseSqlite(
            "Data Source=shashlik-admin-design.db",
            sqlite => sqlite
                .MigrationsAssembly(typeof(SqliteAdminDbContext).Assembly.FullName)
                .MigrationsHistoryTable(ShashlikAdminConstants.MigrationsHistoryTableName));

        return new SqliteAdminDbContext(optionsBuilder.Options);
    }
}
