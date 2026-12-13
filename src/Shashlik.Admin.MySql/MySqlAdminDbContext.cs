using Microsoft.EntityFrameworkCore;

namespace Shashlik.Admin.MySql;

public class MySqlAdminDbContext : ShashlikAdminDbContext
{
    public MySqlAdminDbContext(DbContextOptions<MySqlAdminDbContext> options) : base(options)
    {
    }
}
