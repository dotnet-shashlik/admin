using Microsoft.EntityFrameworkCore;

namespace Shashlik.Admin.Sqlite;

public class SqliteAdminDbContext : ShashlikAdminDbContext
{
    public SqliteAdminDbContext(DbContextOptions<SqliteAdminDbContext> options) : base(options)
    {
    }
}
