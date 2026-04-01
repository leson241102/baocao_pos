using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Console;

/// <summary>
/// Command để kiểm tra tính đầy đủ của sync - so sánh số lượng orders từ API vs Database
/// </summary>
public class CheckSyncCompletenessCommand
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

        services.AddHttpClient<IPancakeApiClient, PancakeSync.Infrastructure.Api.PancakeApiClient>();
        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<CheckSyncCompletenessCommand>>();
        var apiClient = serviceProvider.GetRequiredService<IPancakeApiClient>();
        var dbContext = serviceProvider.GetRequiredService<SyncDbContext>();

        try
        {
            // Parse date range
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
                    toDate = parsedToDate.Date.AddDays(1).AddSeconds(-1); // 23:59:59
                }
            }

            // Mặc định: 01/10/2025 - 31/10/2025
            if (!fromDate.HasValue)
                fromDate = new DateTime(2025, 10, 1, 0, 0, 0, DateTimeKind.Utc);
            if (!toDate.HasValue)
                toDate = new DateTime(2025, 10, 31, 23, 59, 59, DateTimeKind.Utc);
            
            // Đảm bảo DateTime là UTC
            if (fromDate.HasValue && fromDate.Value.Kind != DateTimeKind.Utc)
                fromDate = DateTime.SpecifyKind(fromDate.Value, DateTimeKind.Utc);
            if (toDate.HasValue && toDate.Value.Kind != DateTimeKind.Utc)
                toDate = DateTime.SpecifyKind(toDate.Value, DateTimeKind.Utc);

            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🔍 KIỂM TRA TÍNH ĐẦY ĐỦ CỦA SYNC");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("Date range: {FromDate} - {ToDate}", 
                fromDate.Value.ToString("yyyy-MM-dd HH:mm:ss"), 
                toDate.Value.ToString("yyyy-MM-dd HH:mm:ss"));
            logger.LogInformation("");

            // 1. Đếm orders trong database - sử dụng inserted_at nếu có, nếu không thì dùng created_at
            var dbCount = await dbContext.OrdersSimple
                .Where(o => (o.InsertedAt.HasValue && o.InsertedAt.Value >= fromDate.Value && o.InsertedAt.Value <= toDate.Value) ||
                           (!o.InsertedAt.HasValue && o.CreatedAt >= fromDate.Value && o.CreatedAt <= toDate.Value))
                .CountAsync();
            
            logger.LogInformation("📊 Số orders trong Database: {Count}", dbCount);

            // 2. Đếm orders từ API (không filter ở client-side)
            var apiOrderIds = new HashSet<string>();
            int page = 1;
            bool hasMore = true;
            int totalFromApi = 0;
            int totalOutOfRange = 0;
            int totalWithNullInsertedAt = 0;
            
            DateTime? insertedAtFrom = fromDate.Value.Date;
            DateTime? insertedAtTo = toDate.Value.Date;

            logger.LogInformation("");
            logger.LogInformation("📡 Đang lấy orders từ API (không filter client-side)...");

            while (hasMore)
            {
                try
                {
                    var response = await apiClient.GetOrdersAsync(
                        page: page,
                        limit: pancakeConfig.PageSize,
                        insertedAtFrom: insertedAtFrom,
                        insertedAtTo: insertedAtTo);

                    if (response?.Data == null || response.Data.Count == 0)
                    {
                        hasMore = false;
                        break;
                    }

                    totalFromApi += response.Data.Count;

                    // Đếm orders trong phạm vi và ngoài phạm vi
                    foreach (var order in response.Data)
                    {
                        apiOrderIds.Add(order.Id);
                        
                        if (!order.InsertedAt.HasValue)
                        {
                            totalWithNullInsertedAt++;
                        }
                        else
                        {
                            var orderDate = order.InsertedAt.Value.Date;
                            if (orderDate < fromDate.Value.Date || orderDate > toDate.Value.Date)
                            {
                                totalOutOfRange++;
                            }
                        }
                    }

                    logger.LogInformation("  Trang {Page}: {Count} orders (Tổng từ API: {Total})", 
                        page, response.Data.Count, totalFromApi);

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
                    logger.LogError(ex, "Lỗi khi lấy trang {Page} từ API: {Message}", page, ex.Message);
                    hasMore = false;
                }
            }

            logger.LogInformation("");
            logger.LogInformation("📊 Tổng số orders từ API: {Total}", totalFromApi);
            logger.LogInformation("📊 Số orders unique từ API: {Unique}", apiOrderIds.Count);
            logger.LogInformation("📊 Số orders ngoài phạm vi: {OutOfRange}", totalOutOfRange);
            logger.LogInformation("📊 Số orders không có InsertedAt: {NullInsertedAt}", totalWithNullInsertedAt);

            // 3. So sánh với database - sử dụng inserted_at nếu có
            var dbOrderIds = await dbContext.OrdersSimple
                .Where(o => (o.InsertedAt.HasValue && o.InsertedAt.Value >= fromDate.Value && o.InsertedAt.Value <= toDate.Value) ||
                           (!o.InsertedAt.HasValue && o.CreatedAt >= fromDate.Value && o.CreatedAt <= toDate.Value))
                .Select(o => o.PancakeOrderId)
                .ToListAsync();

            var dbOrderIdsSet = dbOrderIds.ToHashSet();
            var missingInDb = apiOrderIds.Except(dbOrderIdsSet).ToList();
            var extraInDb = dbOrderIdsSet.Except(apiOrderIds).ToList();

            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("📊 KẾT QUẢ SO SÁNH");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("API: {ApiCount} orders", apiOrderIds.Count);
            logger.LogInformation("Database: {DbCount} orders", dbOrderIdsSet.Count);
            logger.LogInformation("Chênh lệch: {Diff} orders", apiOrderIds.Count - dbOrderIdsSet.Count);
            logger.LogInformation("");
            logger.LogInformation("❌ Orders có trong API nhưng KHÔNG có trong Database: {MissingCount}", missingInDb.Count);
            if (missingInDb.Count > 0 && missingInDb.Count <= 20)
            {
                logger.LogInformation("   Sample IDs: {Ids}", string.Join(", ", missingInDb.Take(10)));
            }
            else if (missingInDb.Count > 20)
            {
                logger.LogInformation("   Sample IDs (first 10): {Ids}", string.Join(", ", missingInDb.Take(10)));
            }
            
            logger.LogInformation("");
            logger.LogInformation("➕ Orders có trong Database nhưng KHÔNG có trong API: {ExtraCount}", extraInDb.Count);
            if (extraInDb.Count > 0 && extraInDb.Count <= 20)
            {
                logger.LogInformation("   Sample IDs: {Ids}", string.Join(", ", extraInDb.Take(10)));
            }

            // 4. Phân tích nguyên nhân
            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🔍 PHÂN TÍCH NGUYÊN NHÂN");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            
            if (missingInDb.Count > 0)
            {
                logger.LogWarning("⚠️  Có {Count} orders bị thiếu trong database. Có thể do:", missingInDb.Count);
                logger.LogWarning("   1. Client-side filtering quá chặt (filter theo InsertedAt)");
                logger.LogWarning("   2. Orders bị lỗi khi save (duplicate key, foreign key constraint)");
                logger.LogWarning("   3. Sync dừng sớm do consecutiveOutOfRangePages");
                logger.LogWarning("   4. API filter không hoạt động đúng");
            }
            else
            {
                logger.LogInformation("✅ Tất cả orders từ API đã có trong database!");
            }

            if (totalOutOfRange > 0)
            {
                logger.LogWarning("⚠️  Có {Count} orders từ API ngoài phạm vi ngày. Có thể do API filter không chính xác.", totalOutOfRange);
            }

            if (totalWithNullInsertedAt > 0)
            {
                logger.LogWarning("⚠️  Có {Count} orders không có InsertedAt. Những orders này có thể bị bỏ qua nếu filter quá chặt.", totalWithNullInsertedAt);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi kiểm tra: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }
}

