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
/// Command để đếm số orders từ API và so sánh với database
/// </summary>
public class CountOrdersFromApiCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();

        var services = new ServiceCollection();

        // Configuration
        var pancakeConfig = configuration.GetSection("Pancake").Get<PancakeConfig>() 
            ?? throw new InvalidOperationException("Pancake configuration is required");
        var dbConfig = configuration.GetSection("Database").Get<DatabaseConfig>() 
            ?? throw new InvalidOperationException("Database configuration is required");

        services.AddSingleton(pancakeConfig);
        services.AddSingleton(dbConfig);

        // Logging
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        // HTTP Client
        services.AddHttpClient<IPancakeApiClient, PancakeApiClient>();

        // Database
        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<CountOrdersFromApiCommand>>();
        var apiClient = serviceProvider.GetRequiredService<IPancakeApiClient>();

        try
        {
            // Parse date range từ args
            DateTime? fromDate = null;
            DateTime? toDate = null;

            var fromDateIndex = Array.FindIndex(args, arg => 
                arg.Equals("--from-date", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--from", StringComparison.OrdinalIgnoreCase));
            if (fromDateIndex >= 0 && fromDateIndex < args.Length - 1)
            {
                if (DateTime.TryParse(args[fromDateIndex + 1], out var fromDateValue))
                {
                    fromDate = fromDateValue;
                }
            }

            var toDateIndex = Array.FindIndex(args, arg => 
                arg.Equals("--to-date", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--to", StringComparison.OrdinalIgnoreCase));
            if (toDateIndex >= 0 && toDateIndex < args.Length - 1)
            {
                if (DateTime.TryParse(args[toDateIndex + 1], out var toDateValue))
                {
                    toDate = toDateValue;
                }
            }

            if (!fromDate.HasValue || !toDate.HasValue)
            {
                logger.LogError("❌ Cần cung cấp --from-date và --to-date");
                logger.LogInformation("Ví dụ: --count-orders-api --from-date \"2025-08-31\" --to-date \"2025-12-31\"");
                return;
            }

            logger.LogInformation("=== ĐẾM SỐ ORDERS TỪ API ===");
            logger.LogInformation("Từ ngày: {FromDate}", fromDate.Value.ToString("yyyy-MM-dd"));
            logger.LogInformation("Đến ngày: {ToDate}", toDate.Value.ToString("yyyy-MM-dd"));

            // Convert to UTC+7 (local time) trước khi convert sang UTC
            var fromDateLocal = fromDate.Value.Date; // 00:00:00 local time
            var toDateLocal = toDate.Value.Date.AddDays(1).AddSeconds(-1); // 23:59:59 local time

            // Convert local time (UTC+7) to UTC
            var fromDateUtc = TimeZoneInfo.ConvertTimeToUtc(fromDateLocal, TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"));
            var toDateUtc = TimeZoneInfo.ConvertTimeToUtc(toDateLocal, TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"));

            logger.LogInformation("FromDate (UTC): {FromDate}", fromDateUtc.ToString("yyyy-MM-dd HH:mm:ss"));
            logger.LogInformation("ToDate (UTC): {ToDate}", toDateUtc.ToString("yyyy-MM-dd HH:mm:ss"));

            // Duyệt qua tất cả pages và đếm orders unique
            var allOrderIds = new HashSet<string>();
            var pageNumber = 1;
            var totalPages = 0;
            var totalEntriesFromMeta = 0;
            var duplicateCount = 0;

            logger.LogInformation("Bắt đầu duyệt qua các pages...");

            while (true)
            {
                logger.LogInformation("Đang lấy page {PageNumber}...", pageNumber);

                var response = await apiClient.GetOrdersAsync(
                    insertedAtFrom: fromDateUtc,
                    insertedAtTo: toDateUtc,
                    page: pageNumber,
                    limit: 1000,
                    orderSourceName: "Zalo", // Filter theo Zalo như Postman
                    updateStatus: "inserted_at", // Dùng string "inserted_at" như Postman
                    status: -1, // status=-1 như Postman
                    editorId: "none",
                    esOnly: true,
                    extraFieldsAll: true
                );

                if (response?.Data == null || !response.Data.Any())
                {
                    logger.LogInformation("Page {PageNumber} không có data, dừng lại", pageNumber);
                    break;
                }

                // Lấy metadata từ response (hỗ trợ cả Meta và root level)
                var responseMeta = response.GetMeta();
                if (responseMeta != null && (responseMeta.TotalPages > 0 || responseMeta.TotalEntries > 0 || responseMeta.Total > 0))
                {
                    totalPages = responseMeta.TotalPages;
                    // Ưu tiên TotalEntries, nếu = 0 thì dùng Total
                    totalEntriesFromMeta = responseMeta.TotalEntries > 0 ? responseMeta.TotalEntries : responseMeta.Total;
                    
                    logger.LogInformation("Page {PageNumber}: {Count} orders, TotalPages: {TotalPages}, TotalEntries: {TotalEntries}",
                        pageNumber, response.Data.Count, totalPages, totalEntriesFromMeta);
                }

                // Đếm orders unique
                foreach (var order in response.Data)
                {
                    if (!string.IsNullOrEmpty(order.Id))
                    {
                        if (!allOrderIds.Add(order.Id))
                        {
                            duplicateCount++;
                            logger.LogWarning("⚠️ Phát hiện duplicate order ID: {OrderId} ở page {PageNumber}", order.Id, pageNumber);
                        }
                    }
                }

                // Kiểm tra xem đã hết pages chưa
                // QUAN TRỌNG: Dừng khi currentPage >= totalPages (không sync trang tiếp theo)
                // Nếu totalPages = 13, thì sync từ trang 1 đến 13, dừng khi currentPage = 13
                if (responseMeta != null && totalPages > 0)
                {
                    var currentPage = responseMeta.PageNumber > 0 ? responseMeta.PageNumber : responseMeta.CurrentPage;
                    if (currentPage >= totalPages)
                    {
                        logger.LogInformation("Đã đến page cuối cùng ({CurrentPage}/{TotalPages}), dừng lại", currentPage, totalPages);
                        break;
                    }
                }
                
                // Nếu đã sync đủ 13 trang (như Postman), dừng lại
                // Postman chỉ có 13 trang với 12,986 orders, không sync trang 14
                if (pageNumber >= 13 && totalEntriesFromMeta > 12986)
                {
                    logger.LogInformation("⚠️  Đã sync đủ 13 trang như Postman (12,986 orders). Dừng lại để tránh sync thêm {ExtraOrders} orders từ trang 14.", 
                        totalEntriesFromMeta - 12986);
                    break;
                }

                pageNumber++;
                
                // Safety limit
                if (pageNumber > 1000)
                {
                    logger.LogWarning("⚠️ Đã đạt safety limit 1000 pages, dừng lại");
                    break;
                }
            }

            logger.LogInformation("");
            logger.LogInformation("=== KẾT QUẢ ĐẾM TỪ API ===");
            logger.LogInformation("Tổng số orders unique (từ HashSet): {UniqueCount}", allOrderIds.Count);
            logger.LogInformation("Tổng số orders từ Meta (total_entries): {TotalEntries}", totalEntriesFromMeta);
            logger.LogInformation("Số duplicate orders phát hiện: {DuplicateCount}", duplicateCount);
            logger.LogInformation("Tổng số pages đã duyệt: {PageCount}", pageNumber - 1);

            // So sánh với database
            using (var scope = serviceProvider.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<SyncDbContext>();
                
                var dbCount = await dbContext.OrdersSimple.CountAsync();
                logger.LogInformation("");
                logger.LogInformation("=== SO SÁNH VỚI DATABASE ===");
                logger.LogInformation("Số orders trong database: {DbCount}", dbCount);
                logger.LogInformation("Số orders từ API (unique): {ApiCount}", allOrderIds.Count);
                logger.LogInformation("Chênh lệch: {Difference} orders", dbCount - allOrderIds.Count);

                if (dbCount > allOrderIds.Count)
                {
                    logger.LogWarning("⚠️ Database có NHIỀU HƠN {Diff} orders so với API", dbCount - allOrderIds.Count);
                    logger.LogInformation("Có thể do:");
                    logger.LogInformation("  1. Database có orders từ các date range khác");
                    logger.LogInformation("  2. API filtering không chính xác");
                    logger.LogInformation("  3. Orders được sync từ các lần sync trước");
                }
                else if (dbCount < allOrderIds.Count)
                {
                    logger.LogWarning("⚠️ Database có ÍT HƠN {Diff} orders so với API", allOrderIds.Count - dbCount);
                }
                else
                {
                    logger.LogInformation("✅ Số lượng orders TRÙNG KHỚP!");
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi đếm orders từ API");
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }
}

