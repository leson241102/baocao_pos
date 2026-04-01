using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Console;

/// <summary>
/// Command để tìm orders bị thiếu và phân tích lý do
/// </summary>
public class FindMissingOrdersCommand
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

        var services = new ServiceCollection();
        services.AddSingleton(pancakeConfig);
        services.AddSingleton(dbConfig);

        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        services.AddHttpClient<IPancakeApiClient, PancakeApiClient>();
        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<FindMissingOrdersCommand>>();
        var dbContext = serviceProvider.GetRequiredService<SyncDbContext>();
        var apiClient = serviceProvider.GetRequiredService<IPancakeApiClient>();

        try
        {
            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🔍 TÌM ORDERS BỊ THIẾU");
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
            logger.LogInformation("📊 Bước 2: Lấy tất cả order IDs từ API ({FromDate} - {ToDate})...", 
                fromDate.Value.ToString("yyyy-MM-dd"), toDate.Value.ToString("yyyy-MM-dd"));
            
            var apiOrderIds = new HashSet<string>();
            int page = 1;
            int totalFromApi = 0;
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
                            logger.LogInformation("   Đã gặp {Count} trang trống liên tiếp. Dừng.", consecutiveEmptyPages);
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
                            totalFromApi++;
                        }
                    }
                    
                    if (page % 10 == 0 || page == 1)
                    {
                        logger.LogInformation("   Đã lấy {Count} orders từ trang {Page} (Tổng unique: {Total})", 
                            response.Data.Count, page, apiOrderIds.Count);
                    }
                    
                    if (response.Meta != null && page >= response.Meta.TotalPages)
                    {
                        hasMore = false;
                        logger.LogInformation("   Đã lấy hết {TotalPages} trang từ API", response.Meta.TotalPages);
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
            
            logger.LogInformation("✅ Tìm thấy {Count} orders từ API (tổng {Total} records)", 
                apiOrderIds.Count, totalFromApi);
            logger.LogInformation("");

            // 3. So sánh để tìm orders bị thiếu
            logger.LogInformation("📊 Bước 3: So sánh để tìm orders bị thiếu...");
            var missingOrderIds = apiOrderIds.Except(dbOrderIdsSet).ToList();
            var extraOrderIds = dbOrderIdsSet.Except(apiOrderIds).ToList();
            
            logger.LogInformation("   - Orders trong API: {ApiCount}", apiOrderIds.Count);
            logger.LogInformation("   - Orders trong DB: {DbCount}", dbOrderIds.Count);
            logger.LogInformation("   - Orders bị thiếu trong DB: {MissingCount}", missingOrderIds.Count);
            logger.LogInformation("   - Orders thừa trong DB (không có trong API): {ExtraCount}", extraOrderIds.Count);
            logger.LogInformation("");

            if (missingOrderIds.Count > 0)
            {
                logger.LogWarning("⚠️  Tìm thấy {Count} orders bị thiếu trong database:", missingOrderIds.Count);
                logger.LogWarning("   Danh sách 50 orders đầu tiên bị thiếu:");
                foreach (var orderId in missingOrderIds.Take(50))
                {
                    logger.LogWarning("      - {OrderId}", orderId);
                }
                if (missingOrderIds.Count > 50)
                {
                    logger.LogWarning("      ... và {More} orders khác", missingOrderIds.Count - 50);
                }
                logger.LogInformation("");

                // 4. Phân tích: Kiểm tra xem có orders nào trong DB có InsertedAt ngoài phạm vi không
                logger.LogInformation("📊 Bước 4: Phân tích orders bị thiếu...");
                
                // Lấy một vài orders bị thiếu và thử tìm trong DB với các điều kiện khác
                var sampleMissing = missingOrderIds.Take(10).ToList();
                logger.LogInformation("   Đang kiểm tra {Count} orders mẫu...", sampleMissing.Count);
                
                // Kiểm tra xem có orders nào trong DB có pancake_order_id gần giống không
                foreach (var missingId in sampleMissing)
                {
                    var similar = await dbContext.OrdersSimple
                        .Where(o => o.PancakeOrderId.Contains(missingId) || missingId.Contains(o.PancakeOrderId))
                        .Select(o => o.PancakeOrderId)
                        .FirstOrDefaultAsync();
                    
                    if (similar != null)
                    {
                        logger.LogWarning("   ⚠️  Order {MissingId} có thể bị sai ID. Tìm thấy order tương tự: {Similar}", 
                            missingId, similar);
                    }
                }
            }
            else
            {
                logger.LogInformation("✅ Không có orders nào bị thiếu!");
            }

            if (extraOrderIds.Count > 0)
            {
                logger.LogWarning("⚠️  Tìm thấy {Count} orders trong DB nhưng không có trong API (có thể đã bị xóa trên POS hoặc ngoài phạm vi ngày):", extraOrderIds.Count);
                if (extraOrderIds.Count <= 20)
                {
                    foreach (var orderId in extraOrderIds)
                    {
                        logger.LogWarning("      - {OrderId}", orderId);
                    }
                }
                else
                {
                    foreach (var orderId in extraOrderIds.Take(20))
                    {
                        logger.LogWarning("      - {OrderId}", orderId);
                    }
                    logger.LogWarning("      ... và {More} orders khác", extraOrderIds.Count - 20);
                }
            }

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

