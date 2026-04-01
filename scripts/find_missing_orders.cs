using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Scripts;

/// <summary>
/// Script để tìm orders bị thiếu và phân tích lý do
/// </summary>
class FindMissingOrders
{
    static async Task Main(string[] args)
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
        var logger = serviceProvider.GetRequiredService<ILogger<FindMissingOrders>>();
        var dbContext = serviceProvider.GetRequiredService<SyncDbContext>();
        var apiClient = serviceProvider.GetRequiredService<IPancakeApiClient>();

        try
        {
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🔍 TÌM ORDERS BỊ THIẾU");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("");

            // 1. Lấy tất cả order IDs từ database
            logger.LogInformation("📊 Bước 1: Lấy tất cả order IDs từ database...");
            var dbOrderIds = await dbContext.OrdersSimple
                .Select(o => o.PancakeOrderId)
                .ToListAsync();
            
            logger.LogInformation("✅ Tìm thấy {Count} orders trong database", dbOrderIds.Count);
            logger.LogInformation("");

            // 2. Lấy tất cả order IDs từ API (tháng 1/2026)
            logger.LogInformation("📊 Bước 2: Lấy tất cả order IDs từ API (tháng 1/2026)...");
            var fromDate = new DateTime(2026, 1, 1);
            var toDate = new DateTime(2026, 1, 31);
            
            var apiOrderIds = new HashSet<string>();
            int page = 1;
            int totalFromApi = 0;
            bool hasMore = true;
            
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
                        hasMore = false;
                        break;
                    }
                    
                    foreach (var order in response.Data)
                    {
                        if (!string.IsNullOrEmpty(order.Id))
                        {
                            apiOrderIds.Add(order.Id);
                            totalFromApi++;
                        }
                    }
                    
                    logger.LogInformation("   Đã lấy {Count} orders từ trang {Page} (Tổng: {Total})", 
                        response.Data.Count, page, apiOrderIds.Count);
                    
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
                    logger.LogError(ex, "Lỗi khi lấy orders từ trang {Page}: {Message}", page, ex.Message);
                    break;
                }
            }
            
            logger.LogInformation("✅ Tìm thấy {Count} orders từ API", apiOrderIds.Count);
            logger.LogInformation("");

            // 3. So sánh để tìm orders bị thiếu
            logger.LogInformation("📊 Bước 3: So sánh để tìm orders bị thiếu...");
            var dbOrderIdsSet = new HashSet<string>(dbOrderIds);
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
                logger.LogWarning("   Danh sách 20 orders đầu tiên bị thiếu:");
                foreach (var orderId in missingOrderIds.Take(20))
                {
                    logger.LogWarning("      - {OrderId}", orderId);
                }
                if (missingOrderIds.Count > 20)
                {
                    logger.LogWarning("      ... và {More} orders khác", missingOrderIds.Count - 20);
                }
                logger.LogInformation("");

                // 4. Thử lấy chi tiết một vài orders bị thiếu để phân tích
                logger.LogInformation("📊 Bước 4: Phân tích một vài orders bị thiếu...");
                var sampleMissing = missingOrderIds.Take(5).ToList();
                
                foreach (var orderId in sampleMissing)
                {
                    try
                    {
                        // Thử lấy order từ API để xem thông tin
                        logger.LogInformation("   Đang phân tích order {OrderId}...", orderId);
                        
                        // Lấy từ API bằng cách tìm trong các trang
                        // (API không có endpoint để lấy 1 order cụ thể theo ID trong query)
                        // Nên chúng ta sẽ kiểm tra xem order này có trong response không
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "   Lỗi khi phân tích order {OrderId}: {Message}", orderId, ex.Message);
                    }
                }
            }
            else
            {
                logger.LogInformation("✅ Không có orders nào bị thiếu!");
            }

            if (extraOrderIds.Count > 0)
            {
                logger.LogWarning("⚠️  Tìm thấy {Count} orders trong DB nhưng không có trong API (có thể đã bị xóa trên POS):", extraOrderIds.Count);
                logger.LogWarning("   Danh sách 10 orders đầu tiên:");
                foreach (var orderId in extraOrderIds.Take(10))
                {
                    logger.LogWarning("      - {OrderId}", orderId);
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

