using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PancakeSync.Core.Configuration;

namespace PancakeSync.Console;

/// <summary>
/// Command để xóa tất cả bảng và tạo lại database schema
/// </summary>
public class RecreateDatabaseCommand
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
        var logger = serviceProvider.GetRequiredService<ILogger<RecreateDatabaseCommand>>();

        try
        {
            logger.LogInformation("=== Tạo lại Database Schema ===");
            logger.LogInformation("Provider: {Provider}", dbConfig.Provider);
            logger.LogInformation("Database: {Database}", ExtractDatabaseName(dbConfig.ConnectionString));
            logger.LogWarning("⚠️  CẢNH BÁO: Tất cả dữ liệu trong database sẽ bị XÓA!");
            logger.LogInformation("");

            if (dbConfig.Provider != "PostgreSQL")
            {
                logger.LogWarning("Script này chỉ hỗ trợ PostgreSQL");
                return;
            }

            // Đọc script drop (ưu tiên simple schema)
            var dropScriptPath = FindScriptFile("drop_all_tables_simple.sql");
            if (dropScriptPath == null)
            {
                dropScriptPath = FindScriptFile("drop_all_tables.sql");
            }
            if (dropScriptPath == null)
            {
                logger.LogError("❌ Không tìm thấy file script: drop_all_tables_simple.sql hoặc drop_all_tables.sql");
                return;
            }

            var dropScript = await File.ReadAllTextAsync(dropScriptPath);
            logger.LogInformation("✅ Đã đọc script xóa bảng");

            // Đọc script create (ưu tiên simple schema)
            var createScriptPath = FindScriptFile("create_database_simple.sql");
            if (createScriptPath == null)
            {
                createScriptPath = FindScriptFile("create_database_normalized.sql");
            }
            if (createScriptPath == null)
            {
                createScriptPath = FindScriptFile("create_database.sql");
            }
            if (createScriptPath == null)
            {
                logger.LogError("❌ Không tìm thấy file script: create_database_simple.sql, create_database_normalized.sql hoặc create_database.sql");
                return;
            }

            var createScript = await File.ReadAllTextAsync(createScriptPath);
            logger.LogInformation("✅ Đã đọc script tạo bảng");

            // Kết nối và chạy script
            using var connection = new NpgsqlConnection(dbConfig.ConnectionString);
            await connection.OpenAsync();

            // Bước 1: Xóa tất cả bảng
            logger.LogInformation("");
            logger.LogInformation("🔄 Đang xóa tất cả bảng và dữ liệu cũ...");
            await using var dropCommand = new NpgsqlCommand(dropScript, connection);
            await dropCommand.ExecuteNonQueryAsync();
            logger.LogInformation("✅ Đã xóa tất cả bảng và dữ liệu cũ");

            // Bước 2: Tạo lại các bảng
            logger.LogInformation("");
            logger.LogInformation("🔄 Đang tạo lại các bảng...");
            await using var createCommand = new NpgsqlCommand(createScript, connection);
            await createCommand.ExecuteNonQueryAsync();
            logger.LogInformation("✅ Đã tạo lại tất cả bảng");

            logger.LogInformation("");
            logger.LogInformation("✅ Hoàn thành! Database đã được tạo lại với cấu trúc mới.");
            logger.LogInformation("");
            logger.LogInformation("Các bảng đã được tạo:");
            logger.LogInformation("  - users (nhân viên)");
            logger.LogInformation("  - customers (khách hàng)");
            logger.LogInformation("  - channels (kênh bán)");
            logger.LogInformation("  - pages (fanpage/shop)");
            logger.LogInformation("  - products (sản phẩm)");
            logger.LogInformation("  - orders (đơn hàng - trung tâm)");
            logger.LogInformation("  - order_items (chi tiết đơn hàng)");
            logger.LogInformation("  - payments (thanh toán)");
            logger.LogInformation("  - shipping (vận chuyển)");
            logger.LogInformation("  - order_status_history (lịch sử trạng thái)");
            logger.LogInformation("  - conversations (luồng chat)");
            logger.LogInformation("  - messages (tin nhắn)");
            logger.LogInformation("  - tags (nhãn)");
            logger.LogInformation("  - order_tags, customer_tags (n-n)");
            logger.LogInformation("  - sync_logs");
            logger.LogInformation("");
            logger.LogInformation("Schema đã được thiết kế lại - đơn giản và tập trung vào các bảng chính.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi tạo lại database: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }

    private static string? FindScriptFile(string fileName)
    {
        // Thử các đường dẫn khác nhau
        var paths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "scripts", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "scripts", fileName),
            Path.Combine(AppContext.BaseDirectory, "scripts", fileName)
        };

        foreach (var path in paths)
        {
            var fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return null;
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

