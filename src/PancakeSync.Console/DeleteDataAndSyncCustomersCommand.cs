using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;
using PancakeSync.Service;

namespace PancakeSync.Console;

/// <summary>
/// Command để xóa tất cả dữ liệu và sync lại customers từ tháng trước
/// </summary>
public class DeleteDataAndSyncCustomersCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .Build();

        var pancakeConfig = configuration.GetSection("Pancake").Get<PancakeConfig>()
            ?? throw new InvalidOperationException("Pancake configuration is required");
        var dbConfig = configuration.GetSection("Database").Get<DatabaseConfig>()
            ?? throw new InvalidOperationException("Database configuration is required");
        var syncConfig = configuration.GetSection("Sync").Get<SyncConfig>()
            ?? new SyncConfig();

        var services = new ServiceCollection();
        services.AddSingleton(pancakeConfig);
        services.AddSingleton(dbConfig);
        services.AddSingleton(syncConfig);

        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        services.AddHttpClient<IPancakeApiClient, PancakeApiClient>();
        services.AddSyncDbContext(dbConfig);
        services.AddScoped<ISyncService, SyncService>();

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<DeleteDataAndSyncCustomersCommand>>();

        try
        {
            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🗑️  XÓA DỮ LIỆU VÀ SYNC KHÁCH HÀNG THÁNG TRƯỚC");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("");

            // Bước 1: Xóa tất cả dữ liệu
            logger.LogInformation("📋 BƯỚC 1: Xóa tất cả dữ liệu trong database...");
            logger.LogWarning("⚠️  CẢNH BÁO: Tất cả dữ liệu sẽ bị xóa!");

            string deleteScript;
            var deleteScriptPath = FindScriptFile("delete_all_data.sql", logger);
            if (deleteScriptPath == null)
            {
                logger.LogInformation("💡 Tạo script xóa dữ liệu trực tiếp...");
                deleteScript = GetDeleteDataScript();
            }
            else
            {
                deleteScript = await File.ReadAllTextAsync(deleteScriptPath);
                logger.LogInformation("✅ Đã đọc script xóa dữ liệu từ: {Path}", deleteScriptPath);
            }

            using var connection = new NpgsqlConnection(dbConfig.ConnectionString);
            await connection.OpenAsync();

            await using var deleteCommand = new NpgsqlCommand(deleteScript, connection);
            await deleteCommand.ExecuteNonQueryAsync();
            logger.LogInformation("✅ Đã xóa tất cả dữ liệu");
            logger.LogInformation("");

            // Bước 2: Sync customers từ tháng trước
            logger.LogInformation("📋 BƯỚC 2: Đồng bộ khách hàng từ tháng trước...");
            logger.LogInformation("");

            var syncService = serviceProvider.GetRequiredService<ISyncService>();
            await syncService.SyncCustomersAsync(isInitialSync: false, days: null, lastMonthOnly: true);

            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("✅ HOÀN THÀNH!");
            logger.LogInformation("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi thực hiện: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }

    private static string? FindScriptFile(string fileName, ILogger logger)
    {
        // Thử các đường dẫn khác nhau
        var baseDir = AppContext.BaseDirectory;
        var currentDir = Directory.GetCurrentDirectory();
        var projectRoot = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", ".."));
        
        var paths = new[]
        {
            Path.Combine(projectRoot, "scripts", fileName),
            Path.Combine(currentDir, "scripts", fileName),
            Path.Combine(baseDir, "scripts", fileName),
            Path.Combine(currentDir, "..", "..", "..", "..", "scripts", fileName),
            Path.Combine(baseDir, "..", "..", "..", "..", "scripts", fileName)
        };

        foreach (var path in paths)
        {
            var fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        logger.LogWarning("Không tìm thấy file {FileName}. Đã thử các đường dẫn:", fileName);
        foreach (var path in paths)
        {
            logger.LogWarning("  - {Path}", Path.GetFullPath(path));
        }

        return null;
    }

    private static string GetDeleteDataScript()
    {
        return @"
-- Xóa tất cả dữ liệu (giữ lại cấu trúc bảng)
DO $$ 
BEGIN
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'customer_tags') THEN
        TRUNCATE TABLE customer_tags CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'order_tags') THEN
        TRUNCATE TABLE order_tags CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'messages') THEN
        TRUNCATE TABLE messages CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'conversations') THEN
        TRUNCATE TABLE conversations CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'order_status_history') THEN
        TRUNCATE TABLE order_status_history CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'shipping') THEN
        TRUNCATE TABLE shipping CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'payments') THEN
        TRUNCATE TABLE payments CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'order_items') THEN
        TRUNCATE TABLE order_items CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'orders') THEN
        TRUNCATE TABLE orders CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'customers') THEN
        TRUNCATE TABLE customers CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'products') THEN
        TRUNCATE TABLE products CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'pages') THEN
        TRUNCATE TABLE pages CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'users') THEN
        TRUNCATE TABLE users CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'tags') THEN
        TRUNCATE TABLE tags CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'sync_logs') THEN
        TRUNCATE TABLE sync_logs CASCADE;
    END IF;
END $$;

DO $$ 
BEGIN
    IF EXISTS (SELECT FROM information_schema.sequences WHERE sequence_schema = 'public' AND sequence_name = 'channels_id_seq') THEN
        ALTER SEQUENCE channels_id_seq RESTART WITH 1;
    END IF;
END $$;
";
    }
}

