using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PancakeSync.Core.Configuration;

namespace PancakeSync.Console;

/// <summary>
/// Command để chạy migration script thêm các field mới vào bảng orders
/// </summary>
public class RunMigrationCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddEnvironmentVariables()
            .Build();

        var dbConfig = configuration.GetSection("Database").Get<DatabaseConfig>()
            ?? throw new InvalidOperationException("Database configuration is required");

        var services = new ServiceCollection();
        services.AddSingleton(dbConfig);
        
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<RunMigrationCommand>>();

        try
        {
            logger.LogInformation("=== CHẠY MIGRATION: Thêm các field mới vào bảng orders ===");
            logger.LogInformation("Provider: {Provider}", dbConfig.Provider);
            logger.LogInformation("Database: {Database}", ExtractDatabaseName(dbConfig.ConnectionString));

            if (dbConfig.Provider != "PostgreSQL")
            {
                logger.LogWarning("Script này chỉ hỗ trợ PostgreSQL");
                return;
            }

            // Đọc script SQL - tìm từ nhiều vị trí
            var possiblePaths = new[]
            {
                Path.Combine(Directory.GetCurrentDirectory(), "scripts", "add_missing_order_fields.sql"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "scripts", "add_missing_order_fields.sql"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "scripts", "add_missing_order_fields.sql"),
                Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "scripts", "add_missing_order_fields.sql"))
            };

            string? scriptPath = null;
            foreach (var path in possiblePaths)
            {
                var fullPath = Path.GetFullPath(path);
                if (File.Exists(fullPath))
                {
                    scriptPath = fullPath;
                    break;
                }
            }

            if (!File.Exists(scriptPath))
            {
                logger.LogError("❌ Không tìm thấy file script: add_missing_order_fields.sql");
                logger.LogError("   Đã tìm tại: {Path}", scriptPath);
                return;
            }

            var script = await File.ReadAllTextAsync(scriptPath);
            logger.LogInformation("✅ Đã đọc script SQL từ: {Path}", scriptPath);

            // Kết nối và chạy script
            using var connection = new NpgsqlConnection(dbConfig.ConnectionString);
            await connection.OpenAsync();
            logger.LogInformation("✅ Đã kết nối database");

            logger.LogInformation("📝 Đang chạy script SQL để thêm các columns...");
            await using var command = new NpgsqlCommand(script, connection);
            await command.ExecuteNonQueryAsync();

            logger.LogInformation("");
            logger.LogInformation("✅ Đã cập nhật database schema thành công!");
            logger.LogInformation("");
            logger.LogInformation("Các field đã được thêm vào bảng orders:");
            logger.LogInformation("  - display_id, custom_id, system_id, order_currency");
            logger.LogInformation("  - sub_status, status_name, total_quantity");
            logger.LogInformation("  - tax, fee_marketplace, money_to_collect");
            logger.LogInformation("  - conversation_id, warehouse_id, shop_id");
            logger.LogInformation("  - order_sources, order_sources_name, account_name");
            logger.LogInformation("  - paid_at, picked_up_at, time_assign_care, time_assign_seller");
            logger.LogInformation("  - last_update_status_at, inserted_at");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi chạy migration: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }

    private static string ExtractDatabaseName(string connectionString)
    {
        var parts = connectionString.Split(';');
        foreach (var part in parts)
        {
            if (part.Trim().StartsWith("Database=", StringComparison.OrdinalIgnoreCase))
            {
                return part.Split('=')[1].Trim();
            }
        }
        return "Unknown";
    }
}

