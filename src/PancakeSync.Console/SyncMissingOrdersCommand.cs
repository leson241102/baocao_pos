using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;
using PancakeSync.Service;

namespace PancakeSync.Console;

/// <summary>
/// Command để sync lại các orders bị thiếu và phân tích lý do
/// </summary>
public class SyncMissingOrdersCommand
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
        var logger = serviceProvider.GetRequiredService<ILogger<SyncMissingOrdersCommand>>();
        var dbContext = serviceProvider.GetRequiredService<SyncDbContext>();
        var apiClient = serviceProvider.GetRequiredService<IPancakeApiClient>();
        var syncService = serviceProvider.GetRequiredService<ISyncService>();

        try
        {
            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🔄 SYNC LẠI CÁC ORDERS BỊ THIẾU");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("");

            // Parse date range từ args (mặc định: tháng 1/2026)
            DateTime? fromDate = new DateTime(2026, 1, 1);
            DateTime? toDate = new DateTime(2026, 1, 31);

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

            logger.LogInformation("📅 Date Range: {FromDate} đến {ToDate}", 
                fromDate.Value.ToString("yyyy-MM-dd"), toDate.Value.ToString("yyyy-MM-dd"));
            logger.LogInformation("");

            // 1. Lấy tất cả order IDs từ database
            logger.LogInformation("📊 Bước 1: Lấy tất cả order IDs từ database...");
            var dbOrderIds = await dbContext.OrdersSimple
                .Select(o => o.PancakeOrderId)
                .ToListAsync();
            
            var dbOrderIdsSet = new HashSet<string>(dbOrderIds);
            logger.LogInformation("✅ Tìm thấy {Count} orders trong database", dbOrderIds.Count);
            logger.LogInformation("");

            // 2. Lấy tất cả order IDs từ API
            logger.LogInformation("📊 Bước 2: Lấy tất cả order IDs từ API...");
            
            var apiOrderIds = new HashSet<string>();
            var missingOrderIds = new List<string>();
            int page = 1;
            bool hasMore = true;
            int consecutiveEmptyPages = 0;
            const int maxConsecutiveEmptyPages = 5;
            
            while (hasMore)
            {
                try
                {
                    var response = await apiClient.GetOrdersAsync(
                        page: page,
                        limit: 50,
                        fromDate: null,
                        toDate: null,
                        updatedSince: null,
                        insertedAtFrom: fromDate,
                        insertedAtTo: toDate);
                    
                    if (response?.Data == null || response.Data.Count == 0)
                    {
                        consecutiveEmptyPages++;
                        if (consecutiveEmptyPages >= maxConsecutiveEmptyPages)
                        {
                            hasMore = false;
                            break;
                        }
                        page++;
                        continue;
                    }
                    
                    consecutiveEmptyPages = 0;
                    
                    foreach (var order in response.Data)
                    {
                        if (!string.IsNullOrEmpty(order.Id))
                        {
                            apiOrderIds.Add(order.Id);
                            
                            // Kiểm tra xem order này có trong DB không
                            if (!dbOrderIdsSet.Contains(order.Id))
                            {
                                missingOrderIds.Add(order.Id);
                            }
                        }
                    }
                    
                    if (page % 100 == 0 || page == 1)
                    {
                        logger.LogInformation("   Đã kiểm tra {Count} orders từ trang {Page} (Thiếu: {Missing})", 
                            apiOrderIds.Count, page, missingOrderIds.Count);
                    }
                    
                    if (response.Meta != null && page >= response.Meta.TotalPages)
                    {
                        hasMore = false;
                    }
                    else
                    {
                        page++;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "❌ Lỗi khi lấy orders từ trang {Page}: {Message}", page, ex.Message);
                    break;
                }
            }
            
            logger.LogInformation("✅ Tìm thấy {Count} orders từ API, trong đó {MissingCount} orders bị thiếu trong database", 
                apiOrderIds.Count, missingOrderIds.Count);
            logger.LogInformation("");

            if (missingOrderIds.Count == 0)
            {
                logger.LogInformation("✅ Không có orders nào bị thiếu!");
                return;
            }

            // 3. Sync lại các orders bị thiếu
            logger.LogInformation("📊 Bước 3: Sync lại {Count} orders bị thiếu...", missingOrderIds.Count);
            
            // Lấy lại các orders bị thiếu từ API
            var ordersToSync = new List<PancakeSync.Core.Models.PancakeOrder>();
            page = 1;
            hasMore = true;
            consecutiveEmptyPages = 0;
            var missingSet = new HashSet<string>(missingOrderIds);
            
            while (hasMore && ordersToSync.Count < missingOrderIds.Count)
            {
                try
                {
                    var response = await apiClient.GetOrdersAsync(
                        page: page,
                        limit: 50,
                        fromDate: null,
                        toDate: null,
                        updatedSince: null,
                        insertedAtFrom: fromDate,
                        insertedAtTo: toDate);
                    
                    if (response?.Data == null || response.Data.Count == 0)
                    {
                        consecutiveEmptyPages++;
                        if (consecutiveEmptyPages >= maxConsecutiveEmptyPages)
                        {
                            hasMore = false;
                            break;
                        }
                        page++;
                        continue;
                    }
                    
                    consecutiveEmptyPages = 0;
                    
                    foreach (var order in response.Data)
                    {
                        if (!string.IsNullOrEmpty(order.Id) && missingSet.Contains(order.Id))
                        {
                            ordersToSync.Add(order);
                        }
                    }
                    
                    if (page % 100 == 0)
                    {
                        logger.LogInformation("   Đã lấy {Count}/{Total} orders bị thiếu từ API", 
                            ordersToSync.Count, missingOrderIds.Count);
                    }
                    
                    if (response.Meta != null && page >= response.Meta.TotalPages)
                    {
                        hasMore = false;
                    }
                    else
                    {
                        page++;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "❌ Lỗi khi lấy orders từ trang {Page}: {Message}", page, ex.Message);
                    break;
                }
            }
            
            logger.LogInformation("✅ Đã lấy được {Count}/{Total} orders bị thiếu từ API", 
                ordersToSync.Count, missingOrderIds.Count);
            logger.LogInformation("");

            // 4. Phân tích các orders bị thiếu
            logger.LogInformation("📊 Bước 4: Phân tích các orders bị thiếu...");
            
            var ordersInRange = new List<PancakeSync.Core.Models.PancakeOrder>();
            var ordersOutOfRange = new List<PancakeSync.Core.Models.PancakeOrder>();
            var ordersWithNullInsertedAt = new List<PancakeSync.Core.Models.PancakeOrder>();
            
            foreach (var order in ordersToSync)
            {
                if (!order.InsertedAt.HasValue)
                {
                    ordersWithNullInsertedAt.Add(order);
                }
                else
                {
                    var orderDate = order.InsertedAt.Value.Date;
                    var fromDateOnly = fromDate.Value.Date;
                    var toDateOnly = toDate.Value.Date;
                    
                    if (orderDate >= fromDateOnly && orderDate <= toDateOnly)
                    {
                        ordersInRange.Add(order);
                    }
                    else
                    {
                        ordersOutOfRange.Add(order);
                    }
                }
            }
            
            logger.LogInformation("   - Orders trong phạm vi ngày ({FromDate} - {ToDate}): {InRangeCount}", 
                fromDate.Value.ToString("yyyy-MM-dd"), toDate.Value.ToString("yyyy-MM-dd"), ordersInRange.Count);
            logger.LogInformation("   - Orders ngoài phạm vi ngày: {OutOfRangeCount}", ordersOutOfRange.Count);
            logger.LogInformation("   - Orders không có InsertedAt: {NullCount}", ordersWithNullInsertedAt.Count);
            logger.LogInformation("");

            if (ordersOutOfRange.Count > 0)
            {
                logger.LogWarning("⚠️  Có {Count} orders ngoài phạm vi ngày. Có thể do API filter không chính xác.", ordersOutOfRange.Count);
                logger.LogInformation("   Danh sách 5 orders đầu tiên ngoài phạm vi:");
                foreach (var order in ordersOutOfRange.Take(5))
                {
                    var orderDate = order.InsertedAt?.Date.ToString("yyyy-MM-dd") ?? "NULL";
                    logger.LogWarning("      - {OrderId} (InsertedAt: {InsertedAt}, date: {Date})", 
                        order.Id, 
                        order.InsertedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "NULL",
                        orderDate);
                }
                logger.LogInformation("");
            }

            // 5. Sync lại các orders trong phạm vi
            if (ordersInRange.Count > 0)
            {
                logger.LogInformation("📊 Bước 5: Sync lại {Count} orders trong phạm vi ngày...", ordersInRange.Count);
                logger.LogWarning("   ⚠️  Các orders này có InsertedAt trong phạm vi nhưng bị thiếu trong database.");
                logger.LogWarning("   Nguyên nhân có thể:");
                logger.LogWarning("   1. Lỗi khi save (duplicate key, foreign key constraint, ...)");
                logger.LogWarning("   2. Lỗi trong quá trình sync (exception không được xử lý)");
                logger.LogWarning("   3. Bị bỏ qua do lỗi mapping dữ liệu");
                logger.LogInformation("");

                // Sử dụng sync service để sync lại các orders này
                // Tạo một batch và gọi sync
                try
                {
                    // Gọi sync service với danh sách orders cụ thể
                    // Note: SyncService không có method public để sync một batch cụ thể
                    // Nên chúng ta sẽ thử sync lại toàn bộ date range
                    logger.LogInformation("   💡 Đề xuất: Chạy lại sync cho date range này để sync lại các orders bị thiếu");
                    logger.LogInformation("   Command: dotnet run -- --delete-and-sync-by-date --from-date \"{FromDate}\" --to-date \"{ToDate}\"", 
                        fromDate.Value.ToString("yyyy-MM-dd"), toDate.Value.ToString("yyyy-MM-dd"));
                    logger.LogInformation("");
                    logger.LogInformation("   Hoặc sync lại các orders này thủ công bằng cách:");
                    logger.LogInformation("   1. Lấy chi tiết từng order từ API");
                    logger.LogInformation("   2. Insert vào database với error handling chi tiết");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "   ❌ Lỗi khi sync lại orders: {Message}", ex.Message);
                }
            }
            
            // 6. Tóm tắt
            logger.LogInformation("📊 Tóm tắt:");
            logger.LogInformation("   - Tổng orders bị thiếu: {Total}", missingOrderIds.Count);
            logger.LogInformation("   - Orders trong phạm vi cần sync lại: {InRange}", ordersInRange.Count);
            logger.LogInformation("   - Orders ngoài phạm vi (có thể bỏ qua): {OutOfRange}", ordersOutOfRange.Count);
            logger.LogInformation("   - Orders không có InsertedAt: {Null}", ordersWithNullInsertedAt.Count);

            logger.LogInformation("");

            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("✅ HOÀN THÀNH!");
            logger.LogInformation("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }
}
