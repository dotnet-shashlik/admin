using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Shashlik.Admin.Database;
using Shashlik.Admin.Sqlite;

namespace Shashlik.Admin;

public static class ShashlikAdminSqliteExtensions
{
    public static IShashlikAdminBuilder UseSqlite(
        this IShashlikAdminBuilder builder,
        string connectionString,
        Action<SqliteDbContextOptionsBuilder>? sqliteOptionsAction = null)
    {
        builder.Services.AddShashlikAdminSqlite(connectionString, sqliteOptionsAction);
        return builder;
    }

    public static IServiceCollection AddShashlikAdminSqlite(
        this IServiceCollection services,
        string connectionString,
        Action<SqliteDbContextOptionsBuilder>? sqliteOptionsAction = null)
    {
        services.AddDbContext<SqliteAdminDbContext>(options =>
        {
            options.UseSqlite(connectionString, sqlite =>
            {
                sqlite.MigrationsAssembly(typeof(SqliteAdminDbContext).Assembly.FullName);
                sqlite.MigrationsHistoryTable(ShashlikAdminConstants.MigrationsHistoryTableName);
                sqliteOptionsAction?.Invoke(sqlite);
            });
        });

        services.AddScoped<ShashlikAdminDbContext>(sp => sp.GetRequiredService<SqliteAdminDbContext>());
        services.AddScoped<IAdminDatabaseMigrator, SqliteAdminDatabaseMigrator>();
        return services;
    }
}
