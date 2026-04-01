using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;
using PancakeSync.Service;

namespace PancakeSync.Console;

/// <summary>
/// Command để xóa tất cả dữ liệu và sync lại từ khoảng ngày cụ thể
/// </summary>
public class DeleteDataAndSyncByDateRangeCommand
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
        var logger = serviceProvider.GetRequiredService<ILogger<DeleteDataAndSyncByDateRangeCommand>>();

        try
        {
            // Parse fromDate và toDate từ args
            DateTime? fromDate = null;
            DateTime? toDate = null;

            var fromDateIndex = Array.FindIndex(args, arg => 
                arg.Equals("--from-date", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--from", StringComparison.OrdinalIgnoreCase));
            
            if (fromDateIndex >= 0 && fromDateIndex < args.Length - 1)
            {
                if (DateTime.TryParse(args[fromDateIndex + 1], out var parsedFromDate))
                {
                    fromDate = parsedFromDate.Date;
                }
            }

            var toDateIndex = Array.FindIndex(args, arg => 
                arg.Equals("--to-date", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--to", StringComparison.OrdinalIgnoreCase));
            
            if (toDateIndex >= 0 && toDateIndex < args.Length - 1)
            {
                if (DateTime.TryParse(args[toDateIndex + 1], out var parsedToDate))
                {
                    toDate = parsedToDate.Date;
                }
            }

            // Mặc định: 01/10/2025 00:00 - 31/10/2025 23:59 nếu không có args
            if (!fromDate.HasValue)
                fromDate = new DateTime(2025, 10, 1, 0, 0, 0);
            if (!toDate.HasValue)
                toDate = new DateTime(2025, 10, 31, 23, 59, 59);

            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🗑️  XÓA DỮ LIỆU VÀ SYNC TỪ {FromDate} ĐẾN {ToDate}", 
                fromDate.Value.ToString("yyyy-MM-dd"), toDate.Value.ToString("yyyy-MM-dd"));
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

            // Bước 2: Sync Orders (quan trọng nhất, sẽ sync cả customers, products, users, pages)
            logger.LogInformation("📋 BƯỚC 2: Đồng bộ Orders từ {FromDate} đến {ToDate}...", 
                fromDate.Value.ToString("yyyy-MM-dd"), toDate.Value.ToString("yyyy-MM-dd"));
            logger.LogInformation("");

            // Mặc định: sync TẤT CẢ đơn Zalo có ngày tạo trong khoảng thời gian (không filter theo status)
            // Có thể override bằng args: --all-orders (sync tất cả đơn), --only-received (chỉ đơn đã nhận)
            var onlyZalo = !args.Contains("--all-orders", StringComparer.OrdinalIgnoreCase); // Mặc định: chỉ Zalo
            var onlyReceived = args.Contains("--only-received", StringComparer.OrdinalIgnoreCase) || 
                               args.Contains("--only-received-status", StringComparer.OrdinalIgnoreCase);
            var onlyReturned = args.Contains("--only-returned", StringComparer.OrdinalIgnoreCase);
            var filterByStatusHistory = args.Contains("--filter-by-status-history", StringComparer.OrdinalIgnoreCase);
            
            if (onlyZalo)
            {
                logger.LogInformation("🔍 Chỉ sync đơn có nguồn Zalo (mặc định)");
            }
            else
            {
                logger.LogInformation("📦 Sync TẤT CẢ đơn hàng (không filter theo nguồn)");
            }
            if (onlyReceived)
            {
                logger.LogInformation("🔍 Chỉ sync đơn có trạng thái 'Đã nhận'");
            }
            if (onlyReturned)
            {
                logger.LogInformation("🔍 Chỉ sync đơn có trạng thái 'Đã hoàn'");
            }
            if (!onlyReceived && !onlyReturned)
            {
                logger.LogInformation("📦 Sync TẤT CẢ đơn hàng (không filter theo status) - theo ngày tạo");
            }

            var syncService = serviceProvider.GetRequiredService<ISyncService>();
            await syncService.SyncOrdersAsync(
                isInitialSync: false, 
                days: null, 
                fromDate: fromDate, 
                toDate: toDate,
                onlyZalo: onlyZalo,
                onlyReceivedStatus: onlyReceived);

            // Chỉ filter theo status history nếu được yêu cầu
            if (filterByStatusHistory)
            {
                logger.LogInformation("");
                logger.LogInformation("📋 BƯỚC 2.5: Lọc và xóa orders không có lịch sử thay đổi trạng thái thành 'Đã xác nhận' (status = '1')...");
                logger.LogInformation("");
                
                // Xóa những orders không có status history = "1" (Đã xác nhận)
                await FilterOrdersByStatusHistory(logger, dbConfig);
            }
            else
            {
                logger.LogInformation("");
                logger.LogInformation("ℹ️  Bỏ qua bước filter theo status history (sync TẤT CẢ đơn Zalo có ngày tạo trong khoảng thời gian)");
            }

            // BƯỚC 3: Bỏ qua sync customers riêng vì customers đã được sync khi sync orders
            // SyncCustomersAsync có thể chạy mãi không dừng nếu có quá nhiều customers
            logger.LogInformation("");
            logger.LogInformation("ℹ️  Bỏ qua BƯỚC 3: Sync Customers (customers đã được sync tự động khi sync orders)");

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

    private static async Task FilterOrdersByStatusHistory(ILogger logger, DatabaseConfig dbConfig)
    {
        try
        {
            using var dbContext = new SyncDbContext(
                new DbContextOptionsBuilder<SyncDbContext>()
                    .UseNpgsql(dbConfig.ConnectionString)
                    .Options,
                dbConfig);

            // Đếm tổng số orders trước khi filter
            var totalOrdersBefore = await dbContext.OrdersSimple.CountAsync();
            logger.LogInformation("📊 Tổng số orders trước khi filter: {Count}", totalOrdersBefore);

            // Lấy danh sách order IDs có status history = "1" (Đã xác nhận)
            var ordersWithStatus1 = await (
                from history in dbContext.OrderStatusHistoriesSimple
                where history.NewStatus == "1"
                select history.OrderId
            )
            .Distinct()
            .ToListAsync();

            logger.LogInformation("📊 Số orders có lịch sử thay đổi trạng thái thành 'Đã xác nhận' (status = '1'): {Count}", ordersWithStatus1.Count);

            // Xóa những orders không có trong danh sách ordersWithStatus1
            var ordersToDelete = await dbContext.OrdersSimple
                .Where(o => !ordersWithStatus1.Contains(o.Id))
                .ToListAsync();

            var deleteCount = ordersToDelete.Count;
            logger.LogInformation("🗑️  Sẽ xóa {Count} orders không có lịch sử thay đổi trạng thái thành 'Đã xác nhận'", deleteCount);

            if (deleteCount > 0)
            {
                // Xóa các bảng liên quan trước (CASCADE sẽ tự động xóa)
                // Xóa order_items
                var orderIdsToDelete = ordersToDelete.Select(o => o.Id).ToList();
                var orderItemsToDelete = await dbContext.OrderItemsSimple
                    .Where(oi => orderIdsToDelete.Contains(oi.OrderId))
                    .ToListAsync();
                if (orderItemsToDelete.Any())
                {
                    dbContext.OrderItemsSimple.RemoveRange(orderItemsToDelete);
                    await dbContext.SaveChangesAsync();
                    logger.LogInformation("   ✅ Đã xóa {Count} order_items", orderItemsToDelete.Count);
                }

                // Xóa payments
                var paymentsToDelete = await dbContext.Payments
                    .Where(p => orderIdsToDelete.Contains(p.OrderId))
                    .ToListAsync();
                if (paymentsToDelete.Any())
                {
                    dbContext.Payments.RemoveRange(paymentsToDelete);
                    await dbContext.SaveChangesAsync();
                    logger.LogInformation("   ✅ Đã xóa {Count} payments", paymentsToDelete.Count);
                }

                // Xóa shipping
                var shippingToDelete = await dbContext.ShippingSimple
                    .Where(s => orderIdsToDelete.Contains(s.OrderId))
                    .ToListAsync();
                if (shippingToDelete.Any())
                {
                    dbContext.ShippingSimple.RemoveRange(shippingToDelete);
                    await dbContext.SaveChangesAsync();
                    logger.LogInformation("   ✅ Đã xóa {Count} shipping", shippingToDelete.Count);
                }

                // Xóa order_tags
                var orderTagsToDelete = await dbContext.OrderTagsSimple
                    .Where(ot => orderIdsToDelete.Contains(ot.OrderId))
                    .ToListAsync();
                if (orderTagsToDelete.Any())
                {
                    dbContext.OrderTagsSimple.RemoveRange(orderTagsToDelete);
                    await dbContext.SaveChangesAsync();
                    logger.LogInformation("   ✅ Đã xóa {Count} order_tags", orderTagsToDelete.Count);
                }

                // Xóa order_status_history của các orders này
                var statusHistoriesToDelete = await dbContext.OrderStatusHistoriesSimple
                    .Where(h => orderIdsToDelete.Contains(h.OrderId))
                    .ToListAsync();
                if (statusHistoriesToDelete.Any())
                {
                    dbContext.OrderStatusHistoriesSimple.RemoveRange(statusHistoriesToDelete);
                    await dbContext.SaveChangesAsync();
                    logger.LogInformation("   ✅ Đã xóa {Count} order_status_history", statusHistoriesToDelete.Count);
                }

                // Cuối cùng xóa orders
                dbContext.OrdersSimple.RemoveRange(ordersToDelete);
                await dbContext.SaveChangesAsync();
                logger.LogInformation("   ✅ Đã xóa {Count} orders", deleteCount);
            }

            // Đếm lại sau khi filter
            var totalOrdersAfter = await dbContext.OrdersSimple.CountAsync();
            logger.LogInformation("📊 Tổng số orders sau khi filter: {Count}", totalOrdersAfter);
            logger.LogInformation("✅ Hoàn thành filter orders");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi filter orders: {Message}", ex.Message);
            throw;
        }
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

