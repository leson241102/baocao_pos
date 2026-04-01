using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Console;

/// <summary>
/// Command để tạo database và các bảng
/// </summary>
public class CreateDatabaseCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .Build();

        var dbConfig = configuration.GetSection("Database").Get<DatabaseConfig>()
            ?? throw new InvalidOperationException("Database configuration is required");

        var services = new ServiceCollection();
        
        // Add configuration
        services.AddSingleton(dbConfig);
        
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<CreateDatabaseCommand>>();

        try
        {
            logger.LogInformation("=== Tạo Database và Bảng ===");
            logger.LogInformation("Provider: {Provider}", dbConfig.Provider);
            logger.LogInformation("Database: {Database}", ExtractDatabaseName(dbConfig.ConnectionString));

            using (var scope = serviceProvider.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<SyncDbContext>();
                
                logger.LogInformation("Đang tạo database và các bảng...");
                await dbContext.Database.EnsureCreatedAsync();
                
                logger.LogInformation("✅ Tạo database và bảng thành công!");
                logger.LogInformation("");
                logger.LogInformation("Các bảng đã được tạo:");
                logger.LogInformation("  - orders");
                logger.LogInformation("  - order_items");
                logger.LogInformation("  - customers");
                logger.LogInformation("  - customer_addresses");
                logger.LogInformation("  - products");
                logger.LogInformation("  - sync_logs");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi tạo database: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }

    private static string ExtractDatabaseName(string connectionString)
    {
        // Extract database name from connection string
        var parts = connectionString.Split(';');
        foreach (var part in parts)
        {
            if (part.Trim().StartsWith("Database=", StringComparison.OrdinalIgnoreCase) ||
                part.Trim().StartsWith("Initial Catalog=", StringComparison.OrdinalIgnoreCase))
            {
                return part.Split('=')[1].Trim();
            }
        }
        return "Unknown";
    }
}

