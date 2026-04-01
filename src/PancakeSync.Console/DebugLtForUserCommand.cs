using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Console;

/// <summary>
/// Lệnh debug LT cho 1 nhân viên cụ thể trong tháng 11/2025.
/// Dùng để liệt kê các đơn ĐƯỢC tính LT và KHÔNG được tính LT.
/// </summary>
public static class DebugLtForUserCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        // Cấu hình
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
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

        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<Program>>();

        try
        {
            // Mặc định: nhân viên có số điện thoại 0362259761 trong tên (tháng 11/2025)
            const string targetPhoneKeyword = "0362259761";

            var fromDate = new DateTime(2025, 11, 1, 0, 0, 0, DateTimeKind.Utc);
            var month1Start = fromDate.Date;
            var month1End = month1Start.AddMonths(1);
            var month1StartUtc = DateTime.SpecifyKind(month1Start, DateTimeKind.Utc);
            var month1EndUtc = DateTime.SpecifyKind(month1End, DateTimeKind.Utc);

            using var scope = serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SyncDbContext>();

            // Tìm user
            // EF Core không hỗ trợ Contains với StringComparison trong database provider PostgreSQL,
            // nên load về bộ nhớ rồi filter.
            var users = await dbContext.Users
                .AsNoTracking()
                .ToListAsync();

            var user = users.FirstOrDefault(u =>
                u.FullName != null &&
                u.FullName.Contains(targetPhoneKeyword, StringComparison.OrdinalIgnoreCase));

            if (user == null)
            {
                logger.LogWarning("Không tìm thấy user nào có số điện thoại \"{Phone}\" trong tên.", 
                    targetPhoneKeyword);
                return;
            }

            logger.LogInformation("🔍 Debug LT cho user {FullName} (Id={UserId}) trong tháng 11/2025...", 
                user.FullName, user.Id);

            // Lấy tất cả orders của user trong tháng 11/2025 THEO NGÀY XÁC NHẬN (NewStatus='1')
            var month1Orders = await (
                    from history in dbContext.OrderStatusHistoriesSimple
                    join order in dbContext.OrdersSimple on history.OrderId equals order.Id
                    where history.NewStatus == "1"
                          && history.ChangedAt >= month1StartUtc
                          && history.ChangedAt < month1EndUtc
                          && order.UserId == user.Id
                    select order
                )
                .AsNoTracking()
                .Distinct()
                .OrderBy(o => o.CreatedAt)
                .ToListAsync();

            // Chỉ xét các đơn ĐÃ NHẬN (status = "3") giống logic LT trong ReportsController
            month1Orders = month1Orders
                .Where(o => o.Status != null && o.Status.Trim() == "3")
                .ToList();

            logger.LogInformation("Tổng số đơn trong tháng 11/2025 của user {FullName}: {Count}", 
                user.FullName, month1Orders.Count);

            if (month1Orders.Count == 0)
            {
                logger.LogInformation("Không có đơn nào để kiểm tra LT.");
                return;
            }

            // Load order_items + products cho các đơn này
            var orderIds = month1Orders.Select(o => o.Id).ToList();
            var allOrderItems = await dbContext.OrderItemsSimple
                .Where(oi => orderIds.Contains(oi.OrderId))
                .Include(oi => oi.Product)
                .ToListAsync();

            var orderItemsDict = allOrderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var minTotalAmount = 1500000m / 100m; // = 15000 trong DB
            var shippingFeeProductName = "Cước vận chuyển";

            var ltOrders = new List<string>();
            var nonLtOrders = new List<string>();

            foreach (var order in month1Orders)
            {
                var codeInfo = $"DisplayId={order.DisplayId?.ToString() ?? "null"}, DbId={order.Id}";

                bool qualifies = true;
                var reasons = new List<string>();

                if (!order.TotalAmount.HasValue || order.TotalAmount.Value <= minTotalAmount)
                {
                    qualifies = false;
                    reasons.Add("TotalAmount<=1500000");
                }

                if (!orderItemsDict.TryGetValue(order.Id, out var orderItems) || orderItems.Count == 0)
                {
                    qualifies = false;
                    reasons.Add("NoItems");
                }
                else
                {
                    var hasShippingFee = orderItems.Any(oi =>
                        oi.Product != null &&
                        !string.IsNullOrEmpty(oi.Product.Name) &&
                        oi.Product.Name.Contains(shippingFeeProductName, StringComparison.OrdinalIgnoreCase));

                    if (hasShippingFee)
                    {
                        qualifies = false;
                        reasons.Add("HasShippingFee");
                    }

                    var productCount = orderItems
                        .Where(oi => oi.Product != null && !string.IsNullOrEmpty(oi.Product.Name))
                        .Select(oi => oi.Product!.Name!.Trim())
                        .Distinct()
                        .Count();

                    // Điều kiện mới: >= 3 sản phẩm khác nhau
                    if (productCount < 3)
                    {
                        qualifies = false;
                        reasons.Add("ProductCount<3");
                    }
                }

                if (qualifies)
                {
                    ltOrders.Add(codeInfo);
                }
                else
                {
                    nonLtOrders.Add($"{codeInfo} | Reasons={string.Join(",", reasons)}");
                }
            }

            logger.LogInformation("KẾT QUẢ:");
            logger.LogInformation("Tổng đơn: {Total}, ĐƯỢC tính LT: {LtCount}, KHÔNG được tính LT: {NonLtCount}", 
                month1Orders.Count, ltOrders.Count, nonLtOrders.Count);

            logger.LogInformation("ĐƠN ĐƯỢC TÍNH LT (DisplayId, DbId): {Orders}", 
                string.Join("; ", ltOrders));

            logger.LogInformation("ĐƠN KHÔNG ĐƯỢC TÍNH LT (DisplayId, DbId, Lý do): {Orders}", 
                string.Join("; ", nonLtOrders));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi debug LT cho user: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }
}


