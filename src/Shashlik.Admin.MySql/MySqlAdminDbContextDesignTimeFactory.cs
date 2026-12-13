using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Shashlik.Admin.MySql;

public class MySqlAdminDbContextDesignTimeFactory : IDesignTimeDbContextFactory<MySqlAdminDbContext>
{
    public MySqlAdminDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<MySqlAdminDbContext>();
        optionsBuilder.UseMySql(
            "Server=localhost;Database=shashlik_admin_design;User=root;Password=root;",
            new MySqlServerVersion(new Version(8, 0, 36)),
            mysql => mysql
                .MigrationsAssembly(typeof(MySqlAdminDbContext).Assembly.FullName)
                .MigrationsHistoryTable(ShashlikAdminConstants.MigrationsHistoryTableName));

        return new MySqlAdminDbContext(optionsBuilder.Options);
    }
}
