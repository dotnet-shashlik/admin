using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;
using Shashlik.Admin.Database;
using Shashlik.Admin.PostgreSql;

namespace Shashlik.Admin;

public static class ShashlikAdminPostgreSqlExtensions
{
    public static IShashlikAdminBuilder UsePostgreSql(
        this IShashlikAdminBuilder builder,
        string connectionString,
        Action<NpgsqlDbContextOptionsBuilder>? npgsqlOptionsAction = null)
    {
        builder.Services.AddShashlikAdminPostgreSql(connectionString, npgsqlOptionsAction);
        return builder;
    }

    public static IServiceCollection AddShashlikAdminPostgreSql(
        this IServiceCollection services,
        string connectionString,
        Action<NpgsqlDbContextOptionsBuilder>? npgsqlOptionsAction = null)
    {
        services.AddDbContext<PostgreSqlAdminDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(PostgreSqlAdminDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable(ShashlikAdminConstants.MigrationsHistoryTableName);
                npgsqlOptionsAction?.Invoke(npgsql);
            });
        });

        services.AddScoped<ShashlikAdminDbContext>(sp => sp.GetRequiredService<PostgreSqlAdminDbContext>());
        services.AddScoped<IAdminDatabaseMigrator, PostgreSqlAdminDatabaseMigrator>();
        return services;
    }
}
