using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Console;

public class DebugOrdersCommand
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
        var logger = serviceProvider.GetRequiredService<ILogger<DebugOrdersCommand>>();
        var apiClient = serviceProvider.GetRequiredService<IPancakeApiClient>();

        try
        {
            DateTime? fromDate = new DateTime(2026, 1, 1);
            DateTime? toDate = new DateTime(2026, 1, 31);

            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("🔍 DEBUG: XEM FORMAT CỦA ORDERS TỪ API");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("");

            // Lấy một vài orders từ API
            var response = await apiClient.GetOrdersAsync(
                page: 1,
                limit: 20,
                fromDate: null,
                toDate: null,
                insertedAtFrom: fromDate,
                insertedAtTo: toDate);

            if (response?.Data == null || response.Data.Count == 0)
            {
                logger.LogWarning("⚠️  Không có orders nào từ API");
                return;
            }

            logger.LogInformation("📋 Đã lấy được {Count} orders từ API. Hiển thị 10 orders đầu tiên:", response.Data.Count);
            logger.LogInformation("");

            int count = 0;
            foreach (var order in response.Data.Take(10))
            {
                count++;
                logger.LogInformation("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                logger.LogInformation("Order #{Count}: {OrderId}", count, order.Id);
                logger.LogInformation("  - OrderSources: '{OrderSources}'", order.OrderSources ?? "NULL");
                logger.LogInformation("  - AccountName: '{AccountName}'", order.AccountName ?? "NULL");
                logger.LogInformation("  - Status: {Status}", order.Status?.ToString() ?? "NULL");
                logger.LogInformation("  - StatusName: '{StatusName}'", order.StatusName ?? "NULL");
                logger.LogInformation("  - InsertedAt: {InsertedAt}", order.InsertedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "NULL");
                
                // Kiểm tra xem có phải Zalo không
                var isZalo = !string.IsNullOrEmpty(order.OrderSources) && order.OrderSources.ToUpper().Contains("ZALO");
                logger.LogInformation("  - Is Zalo (OrderSources contains 'ZALO'): {IsZalo}", isZalo);
                
                // Kiểm tra trạng thái "Đã nhận"
                var statusName = order.StatusName?.ToUpper() ?? "";
                var isReceived = statusName.Contains("NHẬN") || statusName.Contains("RECEIVED") || order.Status?.ToString() == "6";
                logger.LogInformation("  - Is Received (StatusName contains 'NHẬN'/'RECEIVED' or Status=6): {IsReceived}", isReceived);
                logger.LogInformation("");
            }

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

