using Microsoft.EntityFrameworkCore;

namespace Shashlik.Admin.PostgreSql;

public class PostgreSqlAdminDbContext : ShashlikAdminDbContext
{
    public PostgreSqlAdminDbContext(DbContextOptions<PostgreSqlAdminDbContext> options) : base(options)
    {
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // Npgsql 6+ 默认将 DateTime 映射为 timestamptz 且禁止写入 Local Kind；统一映射为 timestamp without time zone 以兼容跨库时间戳
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp without time zone");
    }
}
