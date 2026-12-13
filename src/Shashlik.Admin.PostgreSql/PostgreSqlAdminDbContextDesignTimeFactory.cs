using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Shashlik.Admin.PostgreSql;

public class PostgreSqlAdminDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PostgreSqlAdminDbContext>
{
    public PostgreSqlAdminDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgreSqlAdminDbContext>();
        optionsBuilder.UseNpgsql(
            "Host=localhost;Database=shashlik_admin_design;Username=postgres;Password=postgres",
            npgsql => npgsql
                .MigrationsAssembly(typeof(PostgreSqlAdminDbContext).Assembly.FullName)
                .MigrationsHistoryTable(ShashlikAdminConstants.MigrationsHistoryTableName));

        return new PostgreSqlAdminDbContext(optionsBuilder.Options);
    }
}
