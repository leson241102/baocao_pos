using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PancakeSync.Core.Configuration;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

namespace PancakeSync.Infrastructure.Data;

/// <summary>
/// Factory để tạo DbContext với configuration
/// </summary>
public static class DbContextFactory
{
    public static IServiceCollection AddSyncDbContext(this IServiceCollection services, DatabaseConfig dbConfig)
    {
        if (dbConfig.Provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            services.AddDbContext<SyncDbContext>(options =>
                options.UseNpgsql(dbConfig.ConnectionString));
        }
        else if (dbConfig.Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            services.AddDbContext<SyncDbContext>(options =>
                options.UseSqlServer(dbConfig.ConnectionString));
        }
        else if (dbConfig.Provider.Equals("MariaDB", StringComparison.OrdinalIgnoreCase) 
                 || dbConfig.Provider.Equals("MySQL", StringComparison.OrdinalIgnoreCase))
        {
            // Sử dụng MariaDBSyncDbContext cho MariaDB/MySQL
            services.AddDbContext<MariaDBSyncDbContext>(options =>
                options.UseMySql(
                    dbConfig.ConnectionString,
                    ServerVersion.AutoDetect(dbConfig.ConnectionString),
                    mySqlOptions => mySqlOptions.SchemaBehavior(MySqlSchemaBehavior.Ignore)));
        }
        else
        {
            throw new NotSupportedException($"Database provider '{dbConfig.Provider}' is not supported");
        }

        return services;
    }
}

