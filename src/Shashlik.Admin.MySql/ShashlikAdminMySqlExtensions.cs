using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Database;
using Shashlik.Admin.MySql;

namespace Shashlik.Admin;

public static class ShashlikAdminMySqlExtensions
{
    public static IShashlikAdminBuilder UseMySql(
        this IShashlikAdminBuilder builder,
        string connectionString,
        ServerVersion? serverVersion = null,
        Action<MySqlDbContextOptionsBuilder>? mySqlOptionsAction = null)
    {
        builder.Services.AddShashlikAdminMySql(connectionString, serverVersion, mySqlOptionsAction);
        return builder;
    }

    public static IServiceCollection AddShashlikAdminMySql(
        this IServiceCollection services,
        string connectionString,
        ServerVersion? serverVersion = null,
        Action<MySqlDbContextOptionsBuilder>? mySqlOptionsAction = null)
    {
        services.AddDbContext<MySqlAdminDbContext>(options =>
        {
            var resolvedVersion = serverVersion ?? ServerVersion.AutoDetect(connectionString);
            options.UseMySql(connectionString, resolvedVersion, mysql =>
            {
                mysql.MigrationsAssembly(typeof(MySqlAdminDbContext).Assembly.FullName);
                mysql.MigrationsHistoryTable(ShashlikAdminConstants.MigrationsHistoryTableName);
                mySqlOptionsAction?.Invoke(mysql);
            });
        });

        services.AddScoped<ShashlikAdminDbContext>(sp => sp.GetRequiredService<MySqlAdminDbContext>());
        services.AddScoped<IAdminDatabaseMigrator, MySqlAdminDatabaseMigrator>();
        return services;
    }
}
