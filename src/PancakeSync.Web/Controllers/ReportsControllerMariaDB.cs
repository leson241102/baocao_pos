using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities.MariaDB;
using PancakeSync.Infrastructure.Data;
using System.Data;
using System.Globalization;
using System.Linq;

namespace PancakeSync.Web.Controllers;

// Class để lưu thông tin đơn không thỏa mãn điều kiện LT
public class SkippedOrderInfo
{
    public long OrderId { get; set; }
    public string? OrderCode { get; set; }
    public decimal TotalPrice { get; set; }
    public int Status { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
}

// Class để lưu cấu hình combo LT
public class LtCombo
{
    public long Id { get; set; } // Đổi từ int sang long để hỗ trợ timestamp
    public string Name { get; set; } = string.Empty;
    public List<LtComboProduct>? Products { get; set; }
}

public class LtComboProduct
{
    public string ProductId { get; set; } = string.Empty;
    public string VariationId { get; set; } = string.Empty;
    public int MinQuantity { get; set; }
}

[ApiController]
[Route("api/reports")]
public class ReportsControllerMariaDB : ControllerBase
{
    private readonly MariaDBSyncDbContext _dbContext;
    private readonly DatabaseConfig _dbConfig;
    private readonly ILogger<ReportsControllerMariaDB> _logger;

    public ReportsControllerMariaDB(
        MariaDBSyncDbContext dbContext,
        DatabaseConfig dbConfig,
        ILogger<ReportsControllerMariaDB> logger)
    {
        _dbContext = dbContext;
        _dbConfig = dbConfig;
        _logger = logger;
    }

    private static readonly TimeZoneInfo VietnamTimeZone = CreateVietnamTimeZone();

    private static TimeZoneInfo CreateVietnamTimeZone()
    {
        foreach (var id in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("VN", TimeSpan.FromHours(7), "VN", "VN");
    }

    private static bool TryParseVnWallCalendarRangeToUtc(string? fromDayVn, string? toDayVn, out DateTime startUtc, out DateTime endExclusiveUtc)
    {
        startUtc = default;
        endExclusiveUtc = default;
        if (string.IsNullOrWhiteSpace(fromDayVn) || string.IsNullOrWhiteSpace(toDayVn))
            return false;
        if (!DateOnly.TryParse(fromDayVn.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var fd))
            return false;
        if (!DateOnly.TryParse(toDayVn.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var td))
            return false;
        var tz = VietnamTimeZone;
        var startLocal = DateTime.SpecifyKind(fd.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        var endExclusiveLocal = DateTime.SpecifyKind(td.ToDateTime(TimeOnly.MinValue).AddDays(1), DateTimeKind.Unspecified);
        startUtc = TimeZoneInfo.ConvertTimeToUtc(startLocal, tz);
        endExclusiveUtc = TimeZoneInfo.ConvertTimeToUtc(endExclusiveLocal, tz);
        return true;
    }

    private static DateOnly GetVietnamTodayDateOnly()
    {
        var vn = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VietnamTimeZone);
        return DateOnly.FromDateTime(vn);
    }

    private static DateTime VietnamWallDateMidnightToUtc(DateOnly wallDay)
    {
        var local = DateTime.SpecifyKind(wallDay.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, VietnamTimeZone);
    }

    /// <summary>
    /// Lấy báo cáo hiệu suất nhân viên cho MariaDB
    /// Mặc định (query tối ưu): có thể lọc Zalo / loại sale; DATA mặc định theo lịch sử xác nhận (new_status=1).
    /// </summary>
    [HttpGet("performance")]
    public async Task<IActionResult> GetPerformanceReport(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? fromDayVn = null,
        [FromQuery] string? toDayVn = null,
        [FromQuery] decimal? minTotalPrice = null,
        [FromQuery] string? shippingFeeProductId = null,
        [FromQuery] string? combos = null,
        [FromQuery] bool useOptimizedQuery = true,
        // zaloOnly=true: chỉ đơn có order_sources_name chứa Zalo (hành vi cũ).
        [FromQuery] bool zaloOnly = true,
        // useInsertedAtForDataReceived=true: DATA nhận theo inserted_at (khi thiếu order_status_histories).
        [FromQuery] bool useInsertedAtForDataReceived = false,
        // excludeSaleStaff=true: loại user có tên chứa sale/ads (không bắt tên phải có số).
        [FromQuery] bool excludeSaleStaff = true)
    {
        try
        {
            // Nếu useOptimizedQuery = true, sử dụng raw SQL query tối ưu
            if (useOptimizedQuery)
            {
                return await GetPerformanceReportOptimized(fromDate, toDate, zaloOnly, useInsertedAtForDataReceived, excludeSaleStaff, fromDayVn, toDayVn);
            }
            // Tự động kiểm tra và thêm cột LT_Real nếu chưa có (chỉ chạy 1 lần)
            try
            {
                var checkColumnSql = @"
SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = 'customers'
  AND COLUMN_NAME = 'lt_real'";
                var columnExists = await _dbContext.Database.SqlQueryRaw<int>(checkColumnSql).FirstOrDefaultAsync();
                
                if (columnExists == 0)
                {
                    _logger.LogInformation("⚠️ Cột LT_Real chưa tồn tại, đang tự động thêm...");
                    var addColumnSql = @"
SET @dbname = DATABASE();
SET @tablename = 'customers';
SET @columnname = 'lt_real';
SET @preparedStatement = CONCAT('ALTER TABLE ', @tablename, ' ADD COLUMN ', @columnname, ' DECIMAL(10,2) NULL DEFAULT NULL COMMENT ''Số lần mua thực tế thuộc combo (LT thực tế) - có thể là 0.5 cho combo 1/2''');
PREPARE alterIfNotExists FROM @preparedStatement;
EXECUTE alterIfNotExists;
DEALLOCATE PREPARE alterIfNotExists;
SET @indexname = 'idx_customers_lt_real';
SET @preparedStatement = CONCAT('CREATE INDEX ', @indexname, ' ON ', @tablename, '(lt_real)');
PREPARE createIndexIfNotExists FROM @preparedStatement;
EXECUTE createIndexIfNotExists;
DEALLOCATE PREPARE createIndexIfNotExists;
";
                    await _dbContext.Database.ExecuteSqlRawAsync(addColumnSql);
                    _logger.LogInformation("✅ Đã tự động thêm cột LT_Real vào bảng customers");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ Không thể kiểm tra/thêm cột LT_Real tự động: {Message}", ex.Message);
            }
            
            // Mặc định: 5 tháng gần nhất
            if (!fromDate.HasValue)
                fromDate = DateTime.SpecifyKind(DateTime.UtcNow.AddMonths(-5).Date, DateTimeKind.Utc);
            if (!toDate.HasValue)
                toDate = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc);

            // Convert timezone: POS hiển thị UTC+7 nhưng database lưu UTC+0
            var utcOffset = TimeSpan.FromHours(-7);
            var dataReceivedMonthStart = DateTime.SpecifyKind(fromDate.Value.Date.Add(utcOffset), DateTimeKind.Utc);
            var dataReceivedMonthEnd = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).Add(utcOffset), DateTimeKind.Utc);

            _logger.LogInformation("Frontend chọn: {FromDate} đến {ToDate} (UTC+7)", fromDate.Value.Date, toDate.Value.Date);
            _logger.LogInformation("Backend query: {FromDate} đến {ToDate} (UTC+0)", dataReceivedMonthStart, dataReceivedMonthEnd);

            // Load users
            var allUsers = await _dbContext.PosUsers
                .Where(u => u.Name != null)
                .ToListAsync();
            
            _logger.LogInformation("Tổng số users trong database: {Count}", allUsers.Count);

            var users = allUsers
                .Where(u => u.Name != null
                    && u.Name.Any(char.IsDigit)
                    )
                .OrderBy(u => u.Name)
                .ToList();

            _logger.LogInformation("Số users sau khi filter (có số điện thoại): {Count}", users.Count);
            
            if (users.Count > 0)
            {
                _logger.LogInformation("Ví dụ 5 users đầu tiên: {Users}", string.Join(", ", users.Take(5).Select(u => $"{u.Name} (ID: {u.Id})")));
            }

            if (users.Count == 0)
            {
                return Ok(new
                {
                    FromDate = fromDate.Value,
                    ToDate = toDate.Value,
                    Data = new List<PerformanceReportItem>()
                });
            }

            var userIds = users.Select(u => u.Id).ToList();

            // Load confirmed orders: Join vào order_status_histories, filter:
            // - new_status = 1 (Đã xác nhận)
            // - updated_at trong khoảng thời gian
            // - OrderSourcesName chứa "Zalo"
            var confirmedOrdersQuery = await (
                from history in _dbContext.OrderStatusHistories
                join order in _dbContext.Orders on history.OrderId equals order.Id
                where history.NewStatus == 1
                    && history.UpdatedAt >= dataReceivedMonthStart
                    && history.UpdatedAt < dataReceivedMonthEnd
                    && userIds.Contains(order.CreatorId)
                    && order.OrderSourcesName != null
                    && EF.Functions.Like(order.OrderSourcesName, "%Zalo%")
                select new
                {
                    OrderId = order.Id,
                    Order = order,
                    ConfirmedAt = history.UpdatedAt
                }
            )
            .GroupBy(x => x.OrderId)
            .Select(g => g.OrderByDescending(x => x.ConfirmedAt).First())
            .ToListAsync();

            _logger.LogInformation("Tổng số confirmed orders: {Count}", confirmedOrdersQuery.Count);
            
            // Debug: Kiểm tra số orders không có filter
            var totalOrdersInDb = await _dbContext.Orders.CountAsync();
            var totalOrdersWithZalo = await _dbContext.Orders
                .Where(o => o.OrderSourcesName != null && EF.Functions.Like(o.OrderSourcesName, "%Zalo%"))
                .CountAsync();
            
            // DEBUG: Kiểm tra chi tiết các orders có OrderSourcesName
            var sampleOrdersWithSource = await _dbContext.Orders
                .Where(o => o.OrderSourcesName != null)
                .Take(10)
                .Select(o => new { o.Id, o.OrderSourcesName, o.OrderSources })
                .ToListAsync();
            _logger.LogInformation("DEBUG - Ví dụ 10 orders có OrderSourcesName: {Orders}", 
                string.Join(", ", sampleOrdersWithSource.Select(o => $"ID={o.Id}, Name={o.OrderSourcesName}, Sources={o.OrderSources}")));
            
            // DEBUG: Kiểm tra orders trong confirmedOrdersQuery có OrderSourcesName gì
            if (confirmedOrdersQuery.Count > 0)
            {
                var sampleConfirmedOrders = confirmedOrdersQuery.Take(5).Select(x => x.Order).ToList();
                _logger.LogInformation("DEBUG - Ví dụ 5 confirmed orders: {Orders}", 
                    string.Join(", ", sampleConfirmedOrders.Select(o => $"ID={o.Id}, OrderSourcesName={o.OrderSourcesName}, OrderSources={o.OrderSources}")));
            }
            var totalStatusHistories = await _dbContext.OrderStatusHistories
                .Where(h => h.NewStatus == 1)
                .CountAsync();
            var totalStatusHistoriesInRange = await _dbContext.OrderStatusHistories
                .Where(h => h.NewStatus == 1 
                    && h.UpdatedAt >= dataReceivedMonthStart 
                    && h.UpdatedAt < dataReceivedMonthEnd)
                .CountAsync();
            
            _logger.LogInformation("DEBUG - Tổng số orders trong DB: {TotalOrders}", totalOrdersInDb);
            _logger.LogInformation("DEBUG - Tổng số orders có nguồn Zalo: {TotalZaloOrders}", totalOrdersWithZalo);
            _logger.LogInformation("DEBUG - Tổng số status histories có NewStatus=1: {TotalStatus1}", totalStatusHistories);
            _logger.LogInformation("DEBUG - Tổng số status histories có NewStatus=1 trong khoảng thời gian: {TotalInRange}", totalStatusHistoriesInRange);

            // Group orders theo CreatorId
            var ordersByUser = confirmedOrdersQuery
                .Where(x => x.Order.CreatorId != null)
                .GroupBy(x => x.Order.CreatorId!)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Order).ToList());

            // Load order items: Join vào bảng order_items dựa vào OrderId
            var allOrderIds = confirmedOrdersQuery.Select(x => x.Order.Id).Distinct().ToList();
            var allOrderItems = allOrderIds.Count > 0
                ? await _dbContext.OrderItems
                    .Where(oi => allOrderIds.Contains(oi.OrderId))
                    .Include(oi => oi.Product) // Load Product để lấy Product.Name
                    .Include(oi => oi.Variation)
                        .ThenInclude(v => v != null ? v.Product : null!) // Load Product từ Variation
                    .ToListAsync()
                : new List<OrderItem>();

            _logger.LogInformation("Tổng số order items đã load: {Count} cho {OrderCount} orders", allOrderItems.Count, allOrderIds.Count);

            // Group order items theo OrderId để lookup nhanh
            var orderItemsByOrderId = allOrderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());
            
            _logger.LogInformation("Số orders có order items: {Count}", orderItemsByOrderId.Count);

            // Tính toán metrics cho từng user
            var report = new List<PerformanceReportItem>();
            int usersAddedToReport = 0;
            int usersWithOrders = 0;
            int usersSkippedNoOrders = 0;
            
            // Load combos từ database (không nhận từ query string để tránh lỗi 431 Request Header Too Large)
            List<LtCombo>? ltCombos = null;
            try
            {
                var combosFromDb = await _dbContext.Combos
                    .Where(c => c.ComboType == null || c.ComboType == "LT")
                    .GroupBy(c => c.ComboName)
                    .Select(g => new LtCombo
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new LtComboProduct
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToListAsync();
                ltCombos = combosFromDb;
                _logger.LogInformation("✅ Đã load {Count} combos từ database", ltCombos?.Count ?? 0);
            }
            catch (Exception dbEx)
            {
                        _logger.LogError(dbEx, "❌ Không thể load combos từ database: {Error}", dbEx.Message);
                    }
            
            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("⚙️ CẤU HÌNH LT:");
            _logger.LogInformation("   - Số combos: {ComboCount}", ltCombos?.Count ?? 0);
            if (ltCombos != null && ltCombos.Count > 0)
            {
                foreach (var combo in ltCombos)
                {
                    _logger.LogInformation("     Combo: {ComboName} - {ProductCount} sản phẩm", 
                        combo.Name, combo.Products?.Count ?? 0);
                    if (combo.Products != null)
                    {
                        foreach (var p in combo.Products)
                        {
                            _logger.LogInformation("       - ProductId: {ProductId}, VariationId: {VariationId}, MinQuantity: {MinQuantity}", 
                                p.ProductId, p.VariationId, p.MinQuantity);
                        }
                    }
                }
            }
            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("🔍 BẮT ĐẦU TÍNH TOÁN METRICS CHO {UserCount} USERS", users.Count);
            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("Danh sách users sẽ được xử lý:");
            foreach (var u in users.Take(20))
            {
                _logger.LogInformation("  - {Name} (ID: {Id})", u.Name, u.Id);
            }
            if (users.Count > 20)
            {
                _logger.LogInformation("  ... và {MoreCount} users khác", users.Count - 20);
            }
            _logger.LogInformation("═══════════════════════════════════════════════════════════");

            foreach (var user in users)
            {
                try
                {
                    var userConfirmedOrders = ordersByUser.TryGetValue(user.Id, out var orders) ? orders : new List<Order>();

                    if (userConfirmedOrders.Count == 0)
                    {
                        usersSkippedNoOrders++;
                        _logger.LogInformation("⏭️  SKIP user {Name} (ID: {Id}): Không có orders trong tháng", user.Name, user.Id);
                        continue;
                    }
                    else
                    {
                        usersWithOrders++;
                        _logger.LogInformation("✅ User {Name} (ID: {Id}): Có {OrderCount} orders", user.Name, user.Id, userConfirmedOrders.Count);
                    }

                    // Tính các metrics
                    var totalDataReceived = userConfirmedOrders.Count;
                    var totalOrdersReceived = userConfirmedOrders.Count(o => o.Status == 3);
                    var completedOrderCount = userConfirmedOrders.Count(o => o.Status == 5);
                    var cancelledOrderCount = userConfirmedOrders.Count(o => o.Status == 6 || o.Status == 7);
                    var completionRate = totalDataReceived > 0
                        ? (decimal)completedOrderCount / totalDataReceived * 100
                        : 0;

                    var revenueOrders = userConfirmedOrders
                        .Where(o => o.Status == 3 || o.Status == 5)
                        .ToList();

                    // Tính LT Lẻ và LT 1/2 từ orders.lt_type
                    // Chỉ đếm orders có status = 3 (Đã nhận)
                    var ordersForLtCalculation = userConfirmedOrders
                        .Where(o => o.Status == 3)
                        .ToList();
                    
                    // DEBUG: Kiểm tra các đơn hàng cụ thể
                    var targetOrderCodes = new[] { "26197", "26060", "26015" };
                    var targetOrders = ordersForLtCalculation.Where(o =>
                        o.OrderCode != null && targetOrderCodes.Contains(o.OrderCode)).ToList();
                    if (targetOrders.Any())
                    {
                        _logger.LogInformation("🔍 [GetPerformanceReport] Tìm thấy {Count} đơn hàng target trong userConfirmedOrders:", targetOrders.Count);
                        foreach (var order in targetOrders)
                        {
                            _logger.LogInformation("  - OrderId={OrderId}, Status={Status}, Tick={Tick}, LtType={LtType}", 
                                order.Id, order.Status, order.Tick, order.LtType ?? "NULL");
                        }
                    }
                    else
                    {
                        _logger.LogWarning("⚠️ [GetPerformanceReport] KHÔNG tìm thấy đơn hàng 26197, 26060, 26015 trong userConfirmedOrders của user {UserId}", user.Id);
                        // Kiểm tra xem các đơn này có trong database không
                        var ordersInDb = await _dbContext.Orders
                            .Where(o => o.OrderCode != null && targetOrderCodes.Contains(o.OrderCode))
                            .Select(o => new { o.Id, o.Status, o.Tick, o.LtType, o.CreatorId, o.InsertedAt })
                            .ToListAsync();
                        if (ordersInDb.Any())
                        {
                            _logger.LogInformation("🔍 [GetPerformanceReport] Các đơn hàng này có trong DB:");
                            foreach (var order in ordersInDb)
                            {
                                _logger.LogInformation("  - OrderId={OrderId}, Status={Status}, Tick={Tick}, LtType={LtType}, CreatorId={CreatorId}, InsertedAt={InsertedAt}", 
                                    order.Id, order.Status, order.Tick, order.LtType ?? "NULL", order.CreatorId ?? "NULL", order.InsertedAt);
                            }
                        }
                    }
                    
                    // Log chi tiết tất cả ordersForLtCalculation để debug
                    var ltTypeBreakdown = ordersForLtCalculation
                        .GroupBy(o => o.LtType ?? "NULL")
                        .ToDictionary(g => g.Key, g => g.Count());
                    _logger.LogInformation("📊 [GetPerformanceReport] User {UserId} ({Name}): Breakdown lt_type - ODD={OddCount}, HALF={HalfCount}, FULL={FullCount}, NULL={NullCount}, Total={TotalCount}",
                        user.Id, user.Name, 
                        ltTypeBreakdown.TryGetValue("ODD", out var odd) ? odd : 0,
                        ltTypeBreakdown.TryGetValue("HALF", out var half) ? half : 0,
                        ltTypeBreakdown.TryGetValue("FULL", out var full) ? full : 0,
                        ltTypeBreakdown.TryGetValue("NULL", out var nullCount) ? nullCount : 0,
                        ordersForLtCalculation.Count);
                    
                    var ltRuleBuckets = await CalculateLtBucketsByLtRealRuleAsync(
                        ordersForLtCalculation
                            .Where(o => !string.IsNullOrWhiteSpace(o.CustomerId))
                            .Select(o => new LtOrderBucketPoint
                            {
                                CustomerId = o.CustomerId!,
                                LtType = o.LtType,
                                RevenueAmount = o.Cod + (o.Prepaid ?? 0m)
                            })
                            .ToList());

                    var ltLe = ltRuleBuckets.LtLe;
                    var lt12 = ltRuleBuckets.Lt12;
                    var dtLtLe = ltRuleBuckets.DtLtLe;
                    var dtLt12 = ltRuleBuckets.DtLt12;
                    
                    _logger.LogInformation("📊 [GetPerformanceReport] User {UserId} ({Name}): LT Lẻ={LtLe}, LT 1/2={Lt12}", user.Id, user.Name, ltLe, lt12);

                    // Tính LT: Giống logic PostgreSQL cũ - Load TẤT CẢ order items trước, sau đó filter và đếm
                    // Chỉ tính trên các đơn ĐÃ NHẬN (status = 3) giống cột ĐƠN HÀNG
                    // QUAN TRỌNG: Dùng cùng danh sách orders từ userConfirmedOrders (đã được load từ confirmedOrdersQuery)
                    var ltOrdersBase = revenueOrders.Where(o => o.Status == 3).ToList();
                    
                    // DEBUG: Kiểm tra xem orders có ID đúng không
                    if (ltOrdersBase.Count > 0)
                    {
                        var sampleLtOrder = ltOrdersBase.First();
                        _logger.LogInformation("DEBUG LT - Ví dụ order: OrderId={OrderId}, Status={Status}", 
                            sampleLtOrder.Id, sampleLtOrder.Status);
                    }
                    
                    // DEBUG đặc biệt cho nhân viên "Bùi Thị Ngọc 0362259761"
                    var isTargetUser = user.Name != null && user.Name.Contains("Bùi Thị Ngọc") && user.Name.Contains("0362259761");
                    if (isTargetUser)
                    {
                        _logger.LogInformation("═══════════════════════════════════════════════════════════");
                        _logger.LogInformation("🔍 DEBUG ĐẶC BIỆT cho nhân viên: {Name} (ID: {UserId})", user.Name, user.Id);
                        _logger.LogInformation("═══════════════════════════════════════════════════════════");
                        
                        // Lấy TẤT CẢ orders của user này trong tháng 11/2025 (theo ngày tạo đơn)
                        var userAllOrders = await _dbContext.Orders
                            .Where(o => o.CreatorId == user.Id 
                                && o.InsertedAt >= new DateTime(2025, 11, 1, 0, 0, 0, DateTimeKind.Utc)
                                && o.InsertedAt < new DateTime(2025, 12, 1, 0, 0, 0, DateTimeKind.Utc))
                            .OrderBy(o => o.InsertedAt)
                            .ToListAsync();
                        
                        _logger.LogInformation("📋 TẤT CẢ orders trong tháng 11/2025 (theo ngày tạo đơn): {Count} orders", userAllOrders.Count);
                        
                        // Load order items cho tất cả orders - KHÔNG cần Include Product vì chỉ đếm product_id
                        var userOrderIds = userAllOrders.Select(o => o.Id).ToList();
                        var allOrderItemsForUser = userOrderIds.Count > 0
                            ? await _dbContext.OrderItems
                                .Where(oi => userOrderIds.Contains(oi.OrderId))
                                .ToListAsync()
                            : new List<OrderItem>();
                        
                        var orderItemsDictForUser = allOrderItemsForUser
                            .GroupBy(oi => oi.OrderId)
                            .ToDictionary(g => g.Key, g => g.ToList());
                        
                        _logger.LogInformation("📦 Đã load {Count} order items cho {Count} orders", allOrderItemsForUser.Count, userOrderIds.Count);
                        _logger.LogInformation("");
                        
                        // Log chi tiết từng order
                        foreach (var order in userAllOrders)
                        {
                            _logger.LogInformation("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                            _logger.LogInformation("📦 MÃ ĐƠN (orders.id): {OrderId}", order.Id);
                            _logger.LogInformation("   📅 Ngày tạo đơn: {InsertedAt}", order.InsertedAt);
                            _logger.LogInformation("   📊 Status: {Status}", order.Status);
                            _logger.LogInformation("   💰 TotalPrice: {TotalPrice:N0} VND", order.TotalPrice);
                            
                            // Kiểm tra điều kiện LT
                            var ltConditions = new List<string>();
                            var isLtEligible = true;
                            
                            // Điều kiện 1: Status = 3 (Đã nhận)
                            if (order.Status != 3)
                            {
                                isLtEligible = false;
                                ltConditions.Add($"❌ Status = {order.Status} (không phải 3 - Đã nhận)");
                            }
                            else
                            {
                                ltConditions.Add($"✅ Status = 3 (Đã nhận)");
                            }
                            
                            // Điều kiện 2: Có order items
                            if (!orderItemsDictForUser.TryGetValue(order.Id, out var orderItemsForOrder) || orderItemsForOrder.Count == 0)
                            {
                                isLtEligible = false;
                                ltConditions.Add($"❌ Không có order items");
                            }
                            else
                            {
                                ltConditions.Add($"✅ Có {orderItemsForOrder.Count} order items");
                                
                                // Điều kiện 3: Kiểm tra xem order có thỏa mãn 1 trong các combo không
                                bool satisfiesAnyCombo = false;
                                string? matchedComboName = null;
                                
                                if (ltCombos != null && ltCombos.Count > 0)
                                {
                                    // Đếm số lượng từng variation_id trong order
                                    var variationQuantities = orderItemsForOrder
                                        .Where(oi => !string.IsNullOrEmpty(oi.VariationId))
                                        .GroupBy(oi => oi.VariationId!)
                                        .ToDictionary(g => g.Key, g => g.Count());
                                    
                                    // Kiểm tra từng combo
                                    foreach (var combo in ltCombos)
                                    {
                                        if (combo.Products == null || combo.Products.Count == 0) continue;
                                        
                                        bool satisfiesCombo = true;
                                        foreach (var comboProduct in combo.Products)
                                        {
                                            if (string.IsNullOrEmpty(comboProduct.VariationId)) continue;
                                            
                                            // Kiểm tra theo variationId
                                            if (!variationQuantities.TryGetValue(comboProduct.VariationId, out var quantity) ||
                                                quantity < comboProduct.MinQuantity)
                                            {
                                                satisfiesCombo = false;
                                                break;
                                            }
                                        }
                                        
                                        if (satisfiesCombo)
                                        {
                                            satisfiesAnyCombo = true;
                                            matchedComboName = combo.Name;
                                            break;
                                        }
                                    }
                                    
                                    if (satisfiesAnyCombo)
                                    {
                                        ltConditions.Add($"✅ Thỏa mãn combo: {matchedComboName}");
                                    }
                                    else
                                    {
                                        isLtEligible = false;
                                        ltConditions.Add($"❌ Không thỏa mãn combo nào trong {ltCombos.Count} combo");
                                    }
                                }
                                else
                                {
                                    // Nếu không có combo được cấu hình, không tính LT
                                    isLtEligible = false;
                                    ltConditions.Add($"❌ Không có combo nào được cấu hình - không tính LT");
                                }
                            }
                            
                            // Kết luận
                            _logger.LogInformation("   📋 Điều kiện LT:");
                            foreach (var condition in ltConditions)
                            {
                                _logger.LogInformation("      {Condition}", condition);
                            }
                            
                            if (isLtEligible && order.Status == 3)
                            {
                                _logger.LogInformation("   ✅ KẾT LUẬN: Đơn {OrderId} THỎA MÃN ĐIỀU KIỆN LT", order.Id);
                            }
                            else
                            {
                                _logger.LogInformation("   ❌ KẾT LUẬN: Đơn {OrderId} KHÔNG thỏa mãn điều kiện LT", order.Id);
                            }
                            _logger.LogInformation("");
                        }
                        
                        _logger.LogInformation("═══════════════════════════════════════════════════════════");
                    }
                    
                    _logger.LogInformation("DEBUG revenueOrders: Count={Count}", revenueOrders.Count);
                    if (revenueOrders.Count > 0)
                    {
                        _logger.LogInformation("Sample revenueOrders: {Sample}", 
                            string.Join(", ", revenueOrders.Take(5).Select(o => $"{o.Id}(S={o.Status},P={o.TotalPrice})")));
                    }

                    var lt = 0;
                    var ltDebugInfo = new List<string>();
                    
                    _logger.LogInformation("=== DEBUG LT cho user {UserId} ({Name}) ===", user.Id, user.Name);
                    _logger.LogInformation("1. Tổng số revenueOrders (status=3 hoặc 5): {Count}", revenueOrders.Count);
                    _logger.LogInformation("2. Số orders có status=3 (Đã nhận): {Count}", ltOrdersBase.Count);
                    
                    // DEBUG: Kiểm tra dữ liệu trong database
                    if (ltOrdersBase.Count > 0)
                    {
                        var ltOrderIds = ltOrdersBase.Select(o => o.Id).ToList();
                        var sampleOrder = ltOrdersBase.First();
                        _logger.LogInformation("3. DEBUG - Ví dụ order đầu tiên: OrderId={OrderId}, Status={Status}, TotalPrice={TotalPrice}, CreatorId={CreatorId}", 
                            sampleOrder.Id, sampleOrder.Status, sampleOrder.TotalPrice, sampleOrder.CreatorId);
                        
                        // DEBUG: Log thông tin orders
                        _logger.LogInformation("4. DEBUG - Tổng số orders status=3: {Count}", ltOrdersBase.Count);
                        if (ltOrdersBase.Count > 0)
                        {
                            var sampleHighPriceOrder = ltOrdersBase.First();
                            _logger.LogInformation("   Ví dụ: OrderId={OrderId}, TotalPrice={TotalPrice}", 
                                sampleHighPriceOrder.Id, sampleHighPriceOrder.TotalPrice);
                        }
                        
                        // BƯỚC 1: Load TẤT CẢ order items cho các orders có status=3
                        // Mapping chuẩn: order_items.order_id → orders.id
                        var ltOrderIdsAsString = ltOrdersBase.Select(o => o.Id.ToString()).ToList();
                        
                        _logger.LogInformation("5. Đang load TẤT CẢ order items cho {Count} orders...", ltOrderIds.Count);
                        _logger.LogInformation("   Order IDs để query (10 đầu tiên): {OrderIds}", string.Join(", ", ltOrderIds.Take(10)));
                        _logger.LogInformation("   (Mã đơn hiển thị = id) 10 đầu: {OrderIds}", string.Join(", ", ltOrderIdsAsString.Take(10)));
                        _logger.LogInformation("   Kiểu dữ liệu Order IDs: {Type}", ltOrderIds.FirstOrDefault().GetType().Name);
                        
                        // DEBUG: Kiểm tra xem có order items nào trong database không
                        var totalOrderItemsInDb = await _dbContext.OrderItems.CountAsync();
                        _logger.LogInformation("   DEBUG - Tổng số order items trong database: {Count}", totalOrderItemsInDb);
                        
                        if (totalOrderItemsInDb > 0)
                        {
                            // DEBUG: Lấy sample order items và kiểm tra kiểu dữ liệu
                            var sampleOrderItems = await _dbContext.OrderItems
                                .Take(10)
                                .Select(oi => new { oi.OrderId, oi.ProductId, oi.Id })
                                .ToListAsync();
                            _logger.LogInformation("   DEBUG - Ví dụ 10 order items đầu tiên trong DB:");
                            foreach (var item in sampleOrderItems)
                            {
                                _logger.LogInformation("     OrderItem ID={ItemId} (type: {ItemIdType}), OrderId={OrderId} (type: {OrderIdType}), ProductId={ProductId}", 
                                    item.Id, item.Id.GetType().Name, item.OrderId, item.OrderId.GetType().Name, item.ProductId);
                            }
                            
                            // DEBUG: Kiểm tra xem có order items nào có OrderId trùng với ltOrderIds không
                            var sampleOrderIdsFromItems = sampleOrderItems.Select(oi => oi.OrderId).Distinct().ToList();
                            var matchingOrderIds = sampleOrderIdsFromItems.Where(id => ltOrderIds.Contains(id)).ToList();
                            _logger.LogInformation("   DEBUG - Order IDs từ sample items: {OrderIds}", string.Join(", ", sampleOrderIdsFromItems));
                            _logger.LogInformation("   DEBUG - Order IDs khớp với ltOrderIds: {Count}/{Total}", matchingOrderIds.Count, sampleOrderIdsFromItems.Count);
                            
                            // DEBUG: Kiểm tra một order cụ thể có order items không
                            if (ltOrderIds.Count > 0)
                            {
                                var testOrderId = ltOrderIds.First();
                                var testOrderItems = await _dbContext.OrderItems
                                    .Where(oi => oi.OrderId == testOrderId)
                                    .CountAsync();
                                _logger.LogInformation("   DEBUG - Order ID {TestOrderId} có {Count} order items", testOrderId, testOrderItems);
                            }
                        }
                        else
                        {
                            _logger.LogWarning("   ⚠️ KHÔNG CÓ order items nào trong database!");
                        }
                        
                        // Load order items - KHÔNG cần Include Product vì chỉ đếm product_id
                        // DEBUG: Kiểm tra trước khi query
                        _logger.LogInformation("   DEBUG - Đang query order items với {Count} Order IDs", ltOrderIds.Count);
                        _logger.LogInformation("   DEBUG - Order IDs để query (10 đầu tiên): {OrderIds}", 
                            string.Join(", ", ltOrderIds.Take(10)));
                        
                        var allLtOrderItems = await _dbContext.OrderItems
                            .Where(oi => ltOrderIds.Contains(oi.OrderId))
                            .ToListAsync();
                        
                        _logger.LogInformation("6. Đã load {Count} order items cho {Count} orders", allLtOrderItems.Count, ltOrderIds.Count);
                        
                        // DEBUG: Nếu không có order items, kiểm tra chi tiết
                        if (allLtOrderItems.Count == 0 && ltOrderIds.Count > 0)
                        {
                            _logger.LogWarning("   ⚠️ KHÔNG TÌM THẤY order items!");
                            
                            // DEBUG: Thử query một order ID cụ thể
                            var testOrderId = ltOrderIds.First();
                            var testOrderItemsCount = await _dbContext.OrderItems
                                .Where(oi => oi.OrderId == testOrderId)
                                .CountAsync();
                            _logger.LogInformation("   DEBUG - Query trực tiếp OrderId={OrderId}: {Count} items", testOrderId, testOrderItemsCount);
                            
                            // DEBUG: Kiểm tra order này có tồn tại và có OrderSourcesName gì
                            var testOrder = await _dbContext.Orders
                                .Where(o => o.Id == testOrderId)
                                .Select(o => new { o.Id, o.OrderSourcesName, o.OrderSources, o.Status })
                                .FirstOrDefaultAsync();
                            if (testOrder != null)
                            {
                                _logger.LogInformation("   DEBUG - Order tồn tại: ID={Id}, OrderSourcesName={Name}, OrderSources={Sources}, Status={Status}", 
                                    testOrder.Id, testOrder.OrderSourcesName, testOrder.OrderSources, testOrder.Status);
                            }
                            
                            // DEBUG: Kiểm tra xem có order items nào trong database với Order IDs này không
                            var anyOrderItems = await _dbContext.OrderItems
                                .Where(oi => ltOrderIds.Take(5).Contains(oi.OrderId))
                                .Select(oi => new { oi.OrderId, oi.Id })
                                .Take(5)
                                .ToListAsync();
                            if (anyOrderItems.Count > 0)
                            {
                                _logger.LogInformation("   DEBUG - Tìm thấy {Count} order items với Order IDs này: {Items}", 
                                    anyOrderItems.Count, string.Join(", ", anyOrderItems.Select(oi => $"OrderId={oi.OrderId}, ItemId={oi.Id}")));
                            }
                            else
                            {
                                _logger.LogWarning("   ⚠️ KHÔNG có order items nào với Order IDs này trong database!");
                            }
                        }
                        
                        // DEBUG: Kiểm tra chi tiết hơn
                        if (allLtOrderItems.Count == 0 && ltOrderIds.Count > 0)
                        {
                            _logger.LogWarning("   ⚠️ KHÔNG TÌM THẤY order items cho các orders!");
                            _logger.LogInformation("   DEBUG - Thử query trực tiếp một order ID:");
                            var firstOrderId = ltOrderIds.First();
                            var directQuery = await _dbContext.OrderItems
                                .Where(oi => oi.OrderId == firstOrderId)
                                .ToListAsync();
                            _logger.LogInformation("   DEBUG - Query trực tiếp OrderId={OrderId}: {Count} items", firstOrderId, directQuery.Count);
                            
                            // DEBUG: Kiểm tra tất cả order IDs trong database
                            var allOrderIdsInItems = await _dbContext.OrderItems
                                .Select(oi => oi.OrderId)
                                .Distinct()
                                .Take(20)
                                .ToListAsync();
                            _logger.LogInformation("   DEBUG - 20 Order IDs đầu tiên trong order_items table: {OrderIds}", 
                                string.Join(", ", allOrderIdsInItems));
                        }
                        
                        // DEBUG: Kiểm tra xem order items có được load cho từng order không
                        var ordersWithItems = allLtOrderItems.Select(oi => oi.OrderId).Distinct().ToList();
                        var ordersWithoutItems = ltOrderIds.Where(id => !ordersWithItems.Contains(id)).ToList();
                        _logger.LogInformation("   DEBUG - Số orders có order items: {Count}", ordersWithItems.Count);
                        _logger.LogInformation("   DEBUG - Số orders KHÔNG có order items: {Count}", ordersWithoutItems.Count);
                        if (ordersWithoutItems.Count > 0)
                        {
                            _logger.LogInformation("   ⚠️ Orders không có order items (10 đầu tiên): {OrderIds}", 
                                string.Join(", ", ordersWithoutItems.Take(10)));
                            
                            // Kiểm tra xem các orders này có tồn tại trong bảng orders không
                            var sampleOrderWithoutItems = await _dbContext.Orders
                                .Where(o => ordersWithoutItems.Take(5).Contains(o.Id))
                                .Select(o => new { o.Id, o.Status })
                                .ToListAsync();
                            _logger.LogInformation("   DEBUG - Kiểm tra orders trong bảng orders: {Orders}", 
                                string.Join(", ", sampleOrderWithoutItems.Select(o => $"ID={o.Id}, Status={o.Status}")));
                        }
                        
                        // DEBUG: Kiểm tra order items có product_id không
                        var orderItemsWithProductId = allLtOrderItems.Where(oi => !string.IsNullOrEmpty(oi.ProductId)).ToList();
                        _logger.LogInformation("7. DEBUG - Số order items có product_id: {Count}/{Total}", 
                            orderItemsWithProductId.Count, allLtOrderItems.Count);
                        if (orderItemsWithProductId.Count > 0)
                        {
                            var sampleItem = orderItemsWithProductId.First();
                            _logger.LogInformation("   Ví dụ: OrderId={OrderId}, ProductId={ProductId}", 
                                sampleItem.OrderId, sampleItem.ProductId);
                        }
                        
                        // BƯỚC 2: Tạo dictionary để lookup nhanh (giống PostgreSQL)
                        var ltOrderItemsDict = allLtOrderItems
                            .GroupBy(oi => oi.OrderId)
                            .ToDictionary(g => g.Key, g => g.ToList());
                        
                        _logger.LogInformation("8. Đã group order items theo OrderId: {Count} orders có order items", ltOrderItemsDict.Count);
                        
                        // BƯỚC 3: Với mỗi order, kiểm tra điều kiện và đếm LT (giống PostgreSQL)
                        _logger.LogInformation("9. Đang kiểm tra điều kiện LT cho từng order...");
                        
                        int skippedByNoItems = 0;
                        int skippedByShippingFee = 0;
                        int skippedByProductCount = 0;
                        int counted = 0;
                        
                        // Danh sách các đơn không thỏa mãn điều kiện
                        var skippedOrders = new List<SkippedOrderInfo>();
                        
                        foreach (var order in ltOrdersBase)
                            {
                                // Điều kiện 1: Có order items
                                if (!ltOrderItemsDict.TryGetValue(order.Id, out var orderItems) || orderItems.Count == 0)
                                {
                                    skippedByNoItems++;
                                    var skipInfo = new SkippedOrderInfo
                                    {
                                        OrderId = order.Id,
                                        OrderCode = order.OrderCode,
                                        TotalPrice = order.TotalPrice,
                                        Status = order.Status,
                                        Reason = "Không có order items",
                                        Details = "Không tìm thấy order items trong database"
                                    };
                                    skippedOrders.Add(skipInfo);
                                    _logger.LogInformation("❌ SKIP Order (ID: {OrderId}): Không có order items", 
                                        order.Id);
                                    continue;
                                }
                                
                                // Điều kiện 2: Kiểm tra xem order có thỏa mãn 1 trong các combo không
                            bool satisfiesAnyCombo = false;
                            string? matchedComboName = null;
                            
                            if (ltCombos != null && ltCombos.Count > 0)
                            {
                                // Đếm số lượng theo product_id và variation_id trong order
                                // Nếu có variationId thì check theo variationId, nếu không thì check theo productId
                                var productQuantities = orderItems
                                    .Where(oi => !string.IsNullOrEmpty(oi.ProductId))
                                    .GroupBy(oi => new { 
                                        ProductId = oi.ProductId!, 
                                        VariationId = oi.VariationId ?? string.Empty 
                                    })
                                    .ToDictionary(g => g.Key, g => g.Count());
                                
                                // Kiểm tra từng combo
                                foreach (var combo in ltCombos)
                                {
                                    if (combo.Products == null || combo.Products.Count == 0) continue;
                                    
                                    bool satisfiesCombo = true;
                                    foreach (var comboProduct in combo.Products)
                                    {
                                        if (string.IsNullOrEmpty(comboProduct.ProductId)) continue;
                                        
                                        // Nếu có variationId, kiểm tra theo cả productId và variationId
                                        if (!string.IsNullOrEmpty(comboProduct.VariationId))
                                        {
                                            var key = new { ProductId = comboProduct.ProductId, VariationId = comboProduct.VariationId };
                                            if (!productQuantities.TryGetValue(key, out var quantity) ||
                                                quantity < comboProduct.MinQuantity)
                                            {
                                                satisfiesCombo = false;
                                                break;
                                            }
                                        }
                                        else
                                        {
                                            // Nếu không có variationId, kiểm tra theo productId (tổng tất cả variations)
                                            var totalQuantity = productQuantities
                                                .Where(kv => kv.Key.ProductId == comboProduct.ProductId)
                                                .Sum(kv => kv.Value);
                                            
                                            if (totalQuantity < comboProduct.MinQuantity)
                                            {
                                                satisfiesCombo = false;
                                                break;
                                            }
                                        }
                                    }
                                    
                                    if (satisfiesCombo)
                                    {
                                        satisfiesAnyCombo = true;
                                        matchedComboName = combo.Name;
                                        break;
                                    }
                                }
                            }
                            else
                            {
                                // Nếu không có combo được cấu hình, không tính LT
                                satisfiesAnyCombo = false;
                                _logger.LogInformation("⚠️ Không có combo nào được cấu hình - Order {OrderId} không được tính LT", order.Id);
                            }
                            
                            if (satisfiesAnyCombo)
                            {
                                lt++;
                                counted++;
                                _logger.LogInformation("✅ COUNTED Order (ID: {OrderId}): TotalPrice {TotalPrice:N0}, Thỏa mãn combo: {ComboName}", 
                                    order.Id, order.TotalPrice, matchedComboName ?? "Logic cũ (>= 3 sản phẩm)");
                                ltDebugInfo.Add($"Order {order.Id}: TotalPrice {order.TotalPrice}, Thỏa mãn combo: {matchedComboName ?? "Logic cũ"} - ✅ COUNTED");
                            }
                            else
                            {
                                skippedByProductCount++;
                                var skipInfo = new SkippedOrderInfo
                                {
                                    OrderId = order.Id,
                                    OrderCode = order.OrderCode,
                                    TotalPrice = order.TotalPrice,
                                    Status = order.Status,
                                    Reason = "Không thỏa mãn combo nào",
                                    Details = ltCombos != null && ltCombos.Count > 0 
                                        ? $"Không thỏa mãn bất kỳ combo nào trong {ltCombos.Count} combo"
                                        : "Không có combo được cấu hình"
                                };
                                skippedOrders.Add(skipInfo);
                                _logger.LogInformation("❌ SKIP Order (ID: {OrderId}): TotalPrice {TotalPrice:N0}, Không thỏa mãn combo nào", 
                                    order.Id, order.TotalPrice);
                                ltDebugInfo.Add($"Order {order.Id}: TotalPrice {order.TotalPrice}, Không thỏa mãn combo - ❌ SKIP");
                            }
                        }
                        
                        _logger.LogInformation("10. TỔNG KẾT LT:");
                        _logger.LogInformation("   - Tổng orders status=3: {Total}", ltOrdersBase.Count);
                        _logger.LogInformation("   - ✅ COUNTED (thỏa mãn combo): {Count}", counted);
                        _logger.LogInformation("   - ❌ SKIP do không có order items: {Count}", skippedByNoItems);
                        _logger.LogInformation("   - ❌ SKIP do không thỏa mãn combo: {Count}", skippedByProductCount);
                        
                        // Log chi tiết TẤT CẢ các đơn không thỏa mãn điều kiện
                        _logger.LogInformation("");
                        _logger.LogInformation("═══════════════════════════════════════════════════════════");
                        _logger.LogInformation("📋 DANH SÁCH TẤT CẢ CÁC ĐƠN KHÔNG THỎA MÃN ĐIỀU KIỆN LT");
                        _logger.LogInformation("═══════════════════════════════════════════════════════════");
                        _logger.LogInformation("Tổng số đơn không thỏa mãn: {Count}", skippedOrders.Count);
                        
                        if (skippedOrders.Count > 0)
                        {
                            // Group theo lý do
                            var byReason = skippedOrders.GroupBy(o => o.Reason).ToList();
                            foreach (var group in byReason)
                            {
                                _logger.LogInformation("");
                                _logger.LogInformation("📌 Lý do: {Reason} ({Count} đơn)", group.Key, group.Count());
                                foreach (var order in group.Take(50)) // Log tối đa 50 đơn mỗi nhóm
                                {
                                    _logger.LogInformation("   - Đơn (ID: {OrderId}), TotalPrice: {TotalPrice:N0}, Chi tiết: {Details}", 
                                        order.OrderId, order.TotalPrice, order.Details);
                                }
                                if (group.Count() > 50)
                                {
                                    _logger.LogInformation("   ... và {MoreCount} đơn khác", group.Count() - 50);
                                }
                            }
                        }
                        else
                        {
                            _logger.LogInformation("✅ Tất cả các đơn đều thỏa mãn điều kiện LT!");
                        }
                        _logger.LogInformation("═══════════════════════════════════════════════════════════");
                        _logger.LogInformation("   - SKIP do có shipping fee: {Count}", skippedByShippingFee);
                        _logger.LogInformation("   - SKIP do ProductCount < 3: {Count}", skippedByProductCount);
                        _logger.LogInformation("   - ✅ COUNTED (LT): {Count}", counted);
                    }
                    else
                    {
                        ltDebugInfo.Add("Không có orders với status = 3");
                        _logger.LogInformation("3. ⚠️ Không có orders với status = 3 để tính LT");
                    }

                    // Debug logging cho tất cả users để kiểm tra LT
                    _logger.LogInformation("=== KẾT QUẢ LT cho user {UserId} ({Name}) ===", user.Id, user.Name);
                    _logger.LogInformation("Total orders status=3: {Total}, LT = {Lt}", ltOrdersBase.Count, lt);
                    if (ltDebugInfo.Count > 0)
                    {
                        _logger.LogInformation("Chi tiết TẤT CẢ {Count} orders:", ltDebugInfo.Count);
                        foreach (var info in ltDebugInfo)
                        {
                            _logger.LogInformation("  {Info}", info);
                        }
                    }
                    else if (ltOrdersBase.Count > 0)
                    {
                        _logger.LogInformation("⚠️ Không có orders nào thỏa điều kiện LT!");
                    }

                    // LT1..LT4/DT LT1..4 đã chuyển sang rule snapshot customers.lt_real,
                    // không còn dùng timeline FULL theo thứ tự mua.

                    var lt1 = ltRuleBuckets.Lt1;
                    var lt2 = ltRuleBuckets.Lt2;
                    var lt3 = ltRuleBuckets.Lt3;
                    var lt4 = ltRuleBuckets.Lt4;
                    var dtLt1 = ltRuleBuckets.DtLt1;
                    var dtLt2 = ltRuleBuckets.DtLt2;
                    var dtLt3 = ltRuleBuckets.DtLt3;
                    var dtLt4 = ltRuleBuckets.DtLt4;

                    // Doanh thu tổng giữ theo status=3 trong kỳ lọc (không cộng chồng các cột bucket).
                    var revenue = ordersForLtCalculation.Sum(o => o.Cod + (o.Prepaid ?? 0m));

                    if (totalDataReceived > 0 || revenue > 0)
                    {
                        usersAddedToReport++;

                        // Convert user.Id (string) to Guid
                        Guid userId;
                        if (!Guid.TryParse(user.Id, out userId))
                        {
                            using (var md5 = System.Security.Cryptography.MD5.Create())
                            {
                                var hash = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(user.Id));
                                userId = new Guid(hash);
                            }
                        }

                        report.Add(new PerformanceReportItem
                        {
                            Stt = usersAddedToReport,
                            UserId = userId,
                            FullName = user.Name ?? string.Empty,
                            TotalDataReceived = totalDataReceived,
                            TotalOrdersReceived = totalOrdersReceived,
                            CompletedOrders = completedOrderCount,
                            CancelledOrders = cancelledOrderCount,
                            CompletionRate = completionRate,
                            Lt = lt,
                            LtLe = ltLe,
                            Lt12 = lt12,
                            Lt1 = lt1,
                            Lt2 = lt2,
                            Lt3 = lt3,
                            Lt4 = lt4,
                            DtLtLe = dtLtLe,
                            DtLt12 = dtLt12,
                            DtLt1 = dtLt1,
                            DtLt2 = dtLt2,
                            DtLt3 = dtLt3,
                            DtLt4 = dtLt4,
                            Revenue = revenue
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi khi xử lý user {UserId} ({FullName})", user.Id, user.Name);
                }
            }

            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("📊 TỔNG KẾT BÁO CÁO");
            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("Tổng số users sau filter: {TotalUsers}", users.Count);
            _logger.LogInformation("Số users có orders trong tháng: {UsersWithOrders}", usersWithOrders);
            _logger.LogInformation("Số users KHÔNG có orders (đã skip): {UsersSkipped}", usersSkippedNoOrders);
            _logger.LogInformation("Số users được thêm vào báo cáo: {UsersAddedToReport}", usersAddedToReport);
            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            
            if (usersAddedToReport > 0)
            {
                _logger.LogInformation("Danh sách users trong báo cáo:");
                foreach (var item in report)
                {
                    _logger.LogInformation("  {Stt}. {FullName} (ID: {UserId}) - Đơn hàng: {Orders}, LT: {Lt}", 
                        item.Stt, item.FullName, item.UserId, item.TotalOrdersReceived, item.Lt);
                }
            }
            else
            {
                _logger.LogWarning("⚠️  KHÔNG CÓ USER NÀO ĐƯỢC THÊM VÀO BÁO CÁO!");
                _logger.LogWarning("Nguyên nhân có thể:");
                _logger.LogWarning("  1. Không có orders nào trong khoảng thời gian đã chọn");
                _logger.LogWarning("  2. Không có orders nào có OrderSourcesName chứa 'Zalo'");
                _logger.LogWarning("  3. Không có orders nào có NewStatus = 1 trong khoảng thời gian");
            }
            _logger.LogInformation("═══════════════════════════════════════════════════════════");

            return Ok(new
            {
                FromDate = fromDate.Value,
                ToDate = toDate.Value,
                Data = report
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy báo cáo hiệu suất: {Message}", ex.Message);
            return StatusCode(500, new
            {
                error = "Lỗi khi lấy báo cáo hiệu suất",
                message = ex.Message,
                innerException = ex.InnerException?.Message,
                stackTrace = ex.StackTrace
            });
        }
    }

    [HttpGet("revenue-growth")]
    public async Task<IActionResult> GetRevenueGrowth(
        [FromQuery] string mode = "day",
        [FromQuery] string? fromDayVn = null,
        [FromQuery] string? toDayVn = null,
        [FromQuery] int monthSpan = 6,
        [FromQuery] bool useInsertedAtForDataReceived = false,
        [FromQuery] bool zaloOnly = true,
        [FromQuery] bool excludeSaleStaff = true)
    {
        try
        {
            zaloOnly = true;

            var vnTodayD = GetVietnamTodayDateOnly();

            DateTime rangeFromUtc = default;
            DateTime rangeToUtc = default;
            var expectedBuckets = new List<(string Key, string Label)>();
            DateTime firstMonthForLoop = default;
            var isMonthMode = false;
            var isCustomRange = false;
            var isCustomMonthBuckets = false;
            var customMonthLoopCount = 0;
            DateOnly customFd = default;
            DateOnly customTd = default;

            if (!string.IsNullOrWhiteSpace(fromDayVn) && !string.IsNullOrWhiteSpace(toDayVn)
                && DateOnly.TryParse(fromDayVn.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out customFd)
                && DateOnly.TryParse(toDayVn.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out customTd)
                && customFd <= customTd)
            {
                var spanDays = customTd.DayNumber - customFd.DayNumber + 1;
                if (spanDays > 366)
                    return BadRequest(new { error = "Khoảng ngày tối đa 366 ngày." });
                if (!TryParseVnWallCalendarRangeToUtc(fromDayVn, toDayVn, out var crs, out var cre))
                    return BadRequest(new { error = "Khoảng ngày không hợp lệ (fromDayVn / toDayVn)." });
                isCustomRange = true;
                rangeFromUtc = crs;
                rangeToUtc = cre;
                expectedBuckets.Clear();
                if (spanDays >= 31)
                {
                    isCustomMonthBuckets = true;
                    firstMonthForLoop = new DateTime(customFd.Year, customFd.Month, 1);
                    var lastMonth = new DateTime(customTd.Year, customTd.Month, 1);
                    customMonthLoopCount = ((lastMonth.Year - firstMonthForLoop.Year) * 12 + lastMonth.Month - firstMonthForLoop.Month) + 1;
                    if (customMonthLoopCount < 1 || customMonthLoopCount > 24)
                        return BadRequest(new { error = "Khoảng tháng không hợp lệ (tối đa 24 tháng)." });
                    for (var cursor = firstMonthForLoop; cursor <= lastMonth; cursor = cursor.AddMonths(1))
                    {
                        var key = cursor.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                        expectedBuckets.Add((key, cursor.ToString("MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                }
                else
                {
                    for (var d = customFd; d <= customTd; d = d.AddDays(1))
                    {
                        var key = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        expectedBuckets.Add((key, d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                }
            }

            var m = (mode ?? "day").Trim().ToLowerInvariant();
            if (!isCustomRange)
            {
                if (m != "day" && m != "month")
                    return BadRequest(new { error = "mode phải là day hoặc month" });
                if (m == "month")
                {
                    monthSpan = 6;
                    isMonthMode = true;
                    var monthFirst = new DateTime(vnTodayD.Year, vnTodayD.Month, 1);
                    firstMonthForLoop = monthFirst.AddMonths(-(monthSpan - 1));
                    expectedBuckets.Clear();
                    for (var i = 0; i < monthSpan; i++)
                    {
                        var monthDate = firstMonthForLoop.AddMonths(i);
                        var key = monthDate.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                        expectedBuckets.Add((key, monthDate.ToString("MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                }
                else
                {
                    var fromD = vnTodayD.AddDays(-6);
                    var toExclusiveD = vnTodayD.AddDays(1);
                    rangeFromUtc = VietnamWallDateMidnightToUtc(fromD);
                    rangeToUtc = VietnamWallDateMidnightToUtc(toExclusiveD);
                    expectedBuckets.Clear();
                    for (var i = 0; i < 7; i++)
                    {
                        var d = fromD.AddDays(i);
                        var key = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        expectedBuckets.Add((key, d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                    }
                }
            }

            var userWhereClause = excludeSaleStaff
                ? "name IS NOT NULL AND TRIM(name) <> '' AND LOWER(name) NOT LIKE '%sale%' AND LOWER(name) NOT LIKE '%ads%'"
                : "name IS NOT NULL AND TRIM(name) <> ''";
            var zaloClause = "AND o.order_sources_name LIKE '%Zalo%'";

            var dict = new Dictionary<string, decimal>(StringComparer.Ordinal);
            await _dbContext.Database.OpenConnectionAsync();
            try
            {
                var conn = _dbContext.Database.GetDbConnection();

                if (isMonthMode || isCustomMonthBuckets)
                {
                    var sqlMonthInserted = $@"
WITH filtered_users AS (
    SELECT id FROM pos_users WHERE {userWhereClause}
)
SELECT COALESCE(SUM(IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)), 0) AS revenue
FROM orders o
WHERE o.inserted_at >= @start AND o.inserted_at < @end
  AND o.status = 3
  AND o.creator_id IN (SELECT id FROM filtered_users)
  {zaloClause}";
                    var sqlMonthConfirmed = $@"
WITH filtered_users AS (
    SELECT id FROM pos_users WHERE {userWhereClause}
),
confirmed_orders AS (
    SELECT
        o.id AS order_id,
        o.status,
        (IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)) AS revenue_amount
    FROM orders o
    INNER JOIN order_status_histories osh ON osh.order_id = o.id
       AND osh.id = (
            SELECT osh2.id
            FROM order_status_histories osh2
            WHERE osh2.order_id = o.id
              AND osh2.new_status = 1
              AND osh2.updated_at >= @start
              AND osh2.updated_at < @end
            ORDER BY osh2.updated_at DESC, osh2.id DESC
            LIMIT 1
       )
    WHERE o.creator_id IN (SELECT id FROM filtered_users)
      AND o.status NOT IN (6, 7)
      {zaloClause}
)
SELECT COALESCE(SUM(CASE WHEN co.status = 3 THEN IFNULL(co.revenue_amount, 0) ELSE 0 END), 0) AS revenue
FROM confirmed_orders co";

                    var monthsToQuery = isCustomMonthBuckets ? customMonthLoopCount : monthSpan;
                    for (var mi = 0; mi < monthsToQuery; mi++)
                    {
                        var monthDate = firstMonthForLoop.AddMonths(mi);
                        var key = monthDate.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                        var startUtc = VietnamWallDateMidnightToUtc(DateOnly.FromDateTime(monthDate));
                        var endUtc = VietnamWallDateMidnightToUtc(DateOnly.FromDateTime(monthDate.AddMonths(1)));

                        await using var command = conn.CreateCommand();
                        command.CommandText = useInsertedAtForDataReceived ? sqlMonthInserted : sqlMonthConfirmed;
                        var pStart = command.CreateParameter();
                        pStart.ParameterName = "@start";
                        pStart.DbType = DbType.DateTime;
                        pStart.Value = startUtc;
                        command.Parameters.Add(pStart);
                        var pEnd = command.CreateParameter();
                        pEnd.ParameterName = "@end";
                        pEnd.DbType = DbType.DateTime;
                        pEnd.Value = endUtc;
                        command.Parameters.Add(pEnd);

                        await using var reader = await command.ExecuteReaderAsync();
                        if (await reader.ReadAsync())
                        {
                            var rev = reader.IsDBNull(0) ? 0m : Convert.ToDecimal(reader.GetValue(0));
                            dict[key] = rev;
                        }
                    }
                }
                else
                {
                    string sql;
                    if (useInsertedAtForDataReceived)
                    {
                        sql = $@"
WITH filtered_users AS (
    SELECT id FROM pos_users WHERE {userWhereClause}
)
SELECT DATE(DATE_ADD(o.inserted_at, INTERVAL 7 HOUR)) AS bucket_key,
       COALESCE(SUM(IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)), 0) AS revenue
FROM orders o
WHERE o.inserted_at >= @start AND o.inserted_at < @end
  AND o.status = 3
  AND o.creator_id IN (SELECT id FROM filtered_users)
  {zaloClause}
GROUP BY bucket_key
ORDER BY bucket_key";
                    }
                    else
                    {
                        sql = $@"
WITH filtered_users AS (
    SELECT id FROM pos_users WHERE {userWhereClause}
),
confirm_day AS (
    SELECT
        o.id AS order_id,
        DATE(DATE_ADD(osh.updated_at, INTERVAL 7 HOUR)) AS bucket_date,
        (IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)) AS revenue_amount
    FROM orders o
    INNER JOIN order_status_histories osh ON osh.order_id = o.id
        AND osh.new_status = 1
        AND osh.updated_at >= @start
        AND osh.updated_at < @end
    WHERE o.creator_id IN (SELECT id FROM filtered_users)
      AND o.status NOT IN (6, 7)
      {zaloClause}
),
dedup_per_day AS (
    SELECT order_id, bucket_date, MAX(revenue_amount) AS revenue_amount
    FROM confirm_day
    GROUP BY order_id, bucket_date
)
SELECT bucket_date AS bucket_key,
       COALESCE(SUM(revenue_amount), 0) AS revenue
FROM dedup_per_day
GROUP BY bucket_date
ORDER BY bucket_date";
                    }

                    await using var command = conn.CreateCommand();
                    command.CommandText = sql;
                    var pStart = command.CreateParameter();
                    pStart.ParameterName = "@start";
                    pStart.DbType = DbType.DateTime;
                    pStart.Value = rangeFromUtc;
                    command.Parameters.Add(pStart);
                    var pEnd = command.CreateParameter();
                    pEnd.ParameterName = "@end";
                    pEnd.DbType = DbType.DateTime;
                    pEnd.Value = rangeToUtc;
                    command.Parameters.Add(pEnd);

                    await using var reader = await command.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        var keyObj = reader.GetValue(0);
                        var key = keyObj is DateTime dt
                            ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                            : Convert.ToString(keyObj, CultureInfo.InvariantCulture) ?? string.Empty;
                        if (string.IsNullOrEmpty(key)) continue;
                        var rev = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
                        dict[key] = rev;
                    }
                }
            }
            finally
            {
                await _dbContext.Database.CloseConnectionAsync();
            }

            var items = expectedBuckets.Select(b => new
            {
                key = b.Key,
                label = b.Label,
                revenue = dict.TryGetValue(b.Key, out var r) ? r : 0m
            }).ToList();

            return Ok(new
            {
                mode = isCustomRange ? "range" : m,
                monthSpan = isMonthMode ? monthSpan : (int?)null,
                fromDayVn = isCustomRange ? fromDayVn?.Trim() : null,
                toDayVn = isCustomRange ? toDayVn?.Trim() : null,
                customRangeGranularity = isCustomRange ? (isCustomMonthBuckets ? "month" : "day") : null,
                useInsertedAtForDataReceived,
                zaloOnly,
                excludeSaleStaff,
                items,
                total = items.Sum(x => x.revenue)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi revenue-growth: {Message}", ex.Message);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet("employee-revenue-breakdown")]
    public async Task<IActionResult> GetEmployeeRevenueBreakdown(
        [FromQuery] string? creatorId = null,
        [FromQuery] string? fromDayVn = null,
        [FromQuery] string? toDayVn = null,
        [FromQuery] bool useInsertedAtForDataReceived = false,
        [FromQuery] bool zaloOnly = true)
    {
        try
        {
            zaloOnly = true;
            if (string.IsNullOrWhiteSpace(creatorId))
                return BadRequest(new { error = "creatorId là bắt buộc." });
            if (string.IsNullOrWhiteSpace(fromDayVn) || string.IsNullOrWhiteSpace(toDayVn))
                return BadRequest(new { error = "fromDayVn và toDayVn là bắt buộc." });
            if (!TryParseVnWallCalendarRangeToUtc(fromDayVn, toDayVn, out var rangeStartUtc, out var rangeEndExUtc))
                return BadRequest(new { error = "Khoảng ngày không hợp lệ." });
            if (!DateOnly.TryParse(fromDayVn.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var customFd)
                || !DateOnly.TryParse(toDayVn.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var customTd)
                || customFd > customTd)
                return BadRequest(new { error = "Khoảng ngày không hợp lệ." });

            var spanDays = customTd.DayNumber - customFd.DayNumber + 1;
            if (spanDays > 366)
                return BadRequest(new { error = "Khoảng ngày tối đa 366 ngày." });

            var cid = creatorId.Trim();
            var expectedBuckets = new List<(string Key, string Label)>();
            var isMonthBuckets = spanDays >= 31;
            DateTime firstMonthForLoop = default;
            var monthCount = 0;

            if (isMonthBuckets)
            {
                firstMonthForLoop = new DateTime(customFd.Year, customFd.Month, 1);
                var lastMonth = new DateTime(customTd.Year, customTd.Month, 1);
                monthCount = ((lastMonth.Year - firstMonthForLoop.Year) * 12 + lastMonth.Month - firstMonthForLoop.Month) + 1;
                if (monthCount < 1 || monthCount > 24)
                    return BadRequest(new { error = "Khoảng tháng không hợp lệ (tối đa 24 tháng)." });
                for (var cursor = firstMonthForLoop; cursor <= lastMonth; cursor = cursor.AddMonths(1))
                {
                    var key = cursor.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                    expectedBuckets.Add((key, cursor.ToString("MM/yyyy", CultureInfo.InvariantCulture)));
                }
            }
            else
            {
                for (var d = customFd; d <= customTd; d = d.AddDays(1))
                {
                    var key = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    expectedBuckets.Add((key, d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
                }
            }

            var dict = new Dictionary<string, decimal>(StringComparer.Ordinal);
            var zaloClause = zaloOnly ? "AND o.order_sources_name LIKE '%Zalo%'" : string.Empty;

            await _dbContext.Database.OpenConnectionAsync();
            try
            {
                var conn = _dbContext.Database.GetDbConnection();

                if (isMonthBuckets)
                {
                    var sqlMonthInserted = $@"
SELECT COALESCE(SUM(IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)), 0) AS revenue
FROM orders o
WHERE o.inserted_at >= @start AND o.inserted_at < @end
  AND o.status = 3
  AND o.creator_id = @creatorId
  {zaloClause}";
                    var sqlMonthConfirmed = $@"
WITH confirmed_orders AS (
    SELECT
        o.id AS order_id,
        o.status,
        (IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)) AS revenue_amount
    FROM orders o
    INNER JOIN order_status_histories osh ON osh.order_id = o.id
       AND osh.id = (
            SELECT osh2.id
            FROM order_status_histories osh2
            WHERE osh2.order_id = o.id
              AND osh2.new_status = 1
              AND osh2.updated_at >= @start
              AND osh2.updated_at < @end
            ORDER BY osh2.updated_at DESC, osh2.id DESC
            LIMIT 1
       )
    WHERE o.creator_id = @creatorId
      AND o.status NOT IN (6, 7)
      {zaloClause}
)
SELECT COALESCE(SUM(CASE WHEN co.status = 3 THEN IFNULL(co.revenue_amount, 0) ELSE 0 END), 0) AS revenue
FROM confirmed_orders co";

                    for (var mi = 0; mi < monthCount; mi++)
                    {
                        var monthDate = firstMonthForLoop.AddMonths(mi);
                        var key = monthDate.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                        var startUtc = VietnamWallDateMidnightToUtc(DateOnly.FromDateTime(monthDate));
                        var endUtc = VietnamWallDateMidnightToUtc(DateOnly.FromDateTime(monthDate.AddMonths(1)));

                        await using var command = conn.CreateCommand();
                        command.CommandText = useInsertedAtForDataReceived ? sqlMonthInserted : sqlMonthConfirmed;
                        var pStart = command.CreateParameter();
                        pStart.ParameterName = "@start";
                        pStart.DbType = DbType.DateTime;
                        pStart.Value = startUtc;
                        command.Parameters.Add(pStart);
                        var pEnd = command.CreateParameter();
                        pEnd.ParameterName = "@end";
                        pEnd.DbType = DbType.DateTime;
                        pEnd.Value = endUtc;
                        command.Parameters.Add(pEnd);
                        var pCr = command.CreateParameter();
                        pCr.ParameterName = "@creatorId";
                        pCr.DbType = DbType.String;
                        pCr.Value = cid;
                        command.Parameters.Add(pCr);

                        await using var reader = await command.ExecuteReaderAsync();
                        if (await reader.ReadAsync())
                        {
                            var rev = reader.IsDBNull(0) ? 0m : Convert.ToDecimal(reader.GetValue(0));
                            dict[key] = rev;
                        }
                    }
                }
                else
                {
                    string sql;
                    if (useInsertedAtForDataReceived)
                    {
                        sql = $@"
SELECT DATE(DATE_ADD(o.inserted_at, INTERVAL 7 HOUR)) AS bucket_key,
       COALESCE(SUM(IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)), 0) AS revenue
FROM orders o
WHERE o.inserted_at >= @start AND o.inserted_at < @end
  AND o.status = 3
  AND o.creator_id = @creatorId
  {zaloClause}
GROUP BY bucket_key
ORDER BY bucket_key";
                    }
                    else
                    {
                        sql = $@"
WITH confirm_in_range AS (
    SELECT
        o.id AS order_id,
        o.status,
        (IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)) AS revenue_amount,
        osh.updated_at AS confirmed_at
    FROM orders o
    INNER JOIN order_status_histories osh
        ON osh.order_id = o.id
       AND osh.new_status = 1
       AND osh.updated_at >= @start
       AND osh.updated_at < @end
       AND osh.id = (
            SELECT osh2.id
            FROM order_status_histories osh2
            WHERE osh2.order_id = o.id
              AND osh2.new_status = 1
              AND osh2.updated_at >= @start
              AND osh2.updated_at < @end
            ORDER BY osh2.updated_at DESC, osh2.id DESC
            LIMIT 1
       )
    WHERE o.status NOT IN (6, 7)
      AND o.creator_id = @creatorId
      {zaloClause}
),
daily AS (
    SELECT 
        DATE(DATE_ADD(confirmed_at, INTERVAL 7 HOUR)) AS bucket_key,
        revenue_amount
    FROM confirm_in_range
    WHERE status = 3
)
SELECT bucket_key,
       COALESCE(SUM(revenue_amount), 0) AS revenue
FROM daily
GROUP BY bucket_key
ORDER BY bucket_key";
                    }

                    await using var command = conn.CreateCommand();
                    command.CommandText = sql;
                    var pStart = command.CreateParameter();
                    pStart.ParameterName = "@start";
                    pStart.DbType = DbType.DateTime;
                    pStart.Value = rangeStartUtc;
                    command.Parameters.Add(pStart);
                    var pEnd = command.CreateParameter();
                    pEnd.ParameterName = "@end";
                    pEnd.DbType = DbType.DateTime;
                    pEnd.Value = rangeEndExUtc;
                    command.Parameters.Add(pEnd);
                    var pCr = command.CreateParameter();
                    pCr.ParameterName = "@creatorId";
                    pCr.DbType = DbType.String;
                    pCr.Value = cid;
                    command.Parameters.Add(pCr);

                    await using var reader = await command.ExecuteReaderAsync();
                    while (await reader.ReadAsync())
                    {
                        var keyObj = reader.GetValue(0);
                        var key = keyObj is DateTime dt
                            ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                            : Convert.ToString(keyObj, CultureInfo.InvariantCulture) ?? string.Empty;
                        if (string.IsNullOrEmpty(key)) continue;
                        var rev = reader.IsDBNull(1) ? 0m : Convert.ToDecimal(reader.GetValue(1));
                        dict[key] = rev;
                    }
                }
            }
            finally
            {
                await _dbContext.Database.CloseConnectionAsync();
            }

            var items = expectedBuckets.Select(b => new
            {
                key = b.Key,
                label = b.Label,
                revenue = dict.TryGetValue(b.Key, out var r) ? r : 0m
            }).ToList();

            return Ok(new
            {
                fromDayVn = fromDayVn.Trim(),
                toDayVn = toDayVn.Trim(),
                granularity = isMonthBuckets ? "month" : "day",
                useInsertedAtForDataReceived,
                zaloOnly,
                items,
                total = items.Sum(x => x.revenue)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi employee-revenue-breakdown: {Message}", ex.Message);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Lấy danh sách mã đơn hoàn của một nhân viên trong tháng để đối chiếu với POS
    /// </summary>
    [HttpGet("list-completed-orders")]
    public async Task<IActionResult> ListCompletedOrders(
        [FromQuery] string? userPhone = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        try
        {
            if (!fromDate.HasValue || !toDate.HasValue)
            {
                var now = DateTime.UtcNow;
                fromDate = DateTime.SpecifyKind(new DateTime(now.Year, now.Month, 1), DateTimeKind.Utc);
                toDate = DateTime.SpecifyKind(new DateTime(now.Year, now.Month, DateTime.DaysInMonth(now.Year, now.Month), 23, 59, 59), DateTimeKind.Utc);
            }

            // Convert timezone UTC+7 → UTC+0
            var utcOffset = TimeSpan.FromHours(-7);
            var dataReceivedMonthStart = DateTime.SpecifyKind(fromDate.Value.Date.Add(utcOffset), DateTimeKind.Utc);
            var dataReceivedMonthEnd = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).Add(utcOffset), DateTimeKind.Utc);

            // Tìm user
            PosUser? user = null;
            if (!string.IsNullOrEmpty(userPhone))
            {
                var allUsers = await _dbContext.PosUsers.ToListAsync();
                user = allUsers.FirstOrDefault(u =>
                    u.Name != null && u.Name.Contains(userPhone, StringComparison.OrdinalIgnoreCase));
            }

            if (user == null)
            {
                return BadRequest(new { Error = "Không tìm thấy user. Vui lòng cung cấp userPhone." });
            }

            // Lấy orders đã xác nhận trong tháng
            var confirmedOrdersQuery = await (
                from history in _dbContext.OrderStatusHistories
                join order in _dbContext.Orders on history.OrderId equals order.Id
                where history.NewStatus == 1
                    && history.UpdatedAt >= dataReceivedMonthStart
                    && history.UpdatedAt < dataReceivedMonthEnd
                    && order.CreatorId == user.Id
                    && order.OrderSourcesName != null
                    && EF.Functions.Like(order.OrderSourcesName, "%Zalo%")
                select new
                {
                    OrderId = order.Id,
                    Order = order,
                    ConfirmedAt = history.UpdatedAt
                }
            )
            .GroupBy(x => x.OrderId)
            .Select(g => g.OrderByDescending(x => x.ConfirmedAt).First())
            .ToListAsync();

            // Lọc các đơn hoàn (status = 5)
            var completedOrders = confirmedOrdersQuery
                .Where(x => x.Order.Status == 5)
                .Select(x => new
                {
                    OrderId = x.Order.Id,
                    OrderCode = x.Order.OrderCode,
                    ConfirmedAt = x.ConfirmedAt,
                    UpdatedAt = x.Order.UpdatedAt
                })
                .OrderBy(o => o.ConfirmedAt)
                .ToList();

            return Ok(new
            {
                UserName = user.Name,
                FromDate = fromDate.Value,
                ToDate = toDate.Value,
                TotalCompletedOrders = completedOrders.Count,
                CompletedOrderIds = completedOrders.Select(o => o.OrderId).ToList(),
                CompletedOrderCodes = completedOrders.Select(o => o.OrderCode).ToList(),
                CompletedOrders = completedOrders
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy danh sách đơn hoàn: {Message}", ex.Message);
            return StatusCode(500, new { Error = ex.Message });
        }
    }

    /// <summary>
    /// Kiểm tra đơn hàng có tồn tại trong database không
    /// </summary>
    [HttpGet("check-order")]
    public async Task<IActionResult> CheckOrder([FromQuery] string orderCode)
    {
        try
        {
            if (string.IsNullOrEmpty(orderCode))
            {
                return BadRequest(new { Error = "Vui lòng cung cấp orderCode (mã đơn POS / orders.order_code); có thể thử số orders.id nếu không khớp mã." });
            }

            var term = orderCode.Trim();
            // Ưu tiên mã POS (order_code) như trước; chỉ fallback theo orders.id nếu không khớp
            var order = await _dbContext.Orders.FirstOrDefaultAsync(o => o.OrderCode == term);
            if (order == null && long.TryParse(term, NumberStyles.Integer, CultureInfo.InvariantCulture, out var orderId))
            {
                order = await _dbContext.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
            }

            if (order == null)
            {
                return Ok(new
                {
                    OrderId = (long?)null,
                    OrderCode = term,
                    Exists = false,
                    Message = "Không tìm thấy đơn hàng trong database"
                });
            }

            var creator = await _dbContext.PosUsers
                .Where(u => u.Id == order.CreatorId)
                .FirstOrDefaultAsync();

            var statusHistories = await _dbContext.OrderStatusHistories
                .Where(h => h.OrderId == order.Id)
                .OrderByDescending(h => h.UpdatedAt)
                .ToListAsync();

            return Ok(new
            {
                OrderId = order.Id,
                OrderCode = order.OrderCode,
                Exists = true,
                Order = new
                {
                    OrderId = order.Id,
                    OrderCode = order.OrderCode,
                    Status = order.Status,
                    StatusName = order.StatusName,
                    CreatorId = order.CreatorId,
                    CreatorName = creator?.Name,
                    OrderSourcesName = order.OrderSourcesName,
                    TotalPrice = order.TotalPrice,
                    InsertedAt = order.InsertedAt,
                    UpdatedAt = order.UpdatedAt
                },
                StatusHistories = statusHistories.Select(h => new
                {
                    OldStatus = h.OldStatus,
                    NewStatus = h.NewStatus,
                    UpdatedAt = h.UpdatedAt
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi kiểm tra đơn hàng: {Message}", ex.Message);
            return StatusCode(500, new { Error = ex.Message });
        }
    }

    /// <summary>
    /// Debug endpoint để kiểm tra tháng 5/2024
    /// </summary>
    [HttpGet("debug-may-2024")]
    public async Task<IActionResult> DebugMay2024()
    {
        try
        {
            // Tháng 5/2024: từ 01/05/2024 đến 31/05/2024 (UTC+7)
            var fromDate = new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            var toDate = new DateTime(2024, 5, 31, 23, 59, 59, DateTimeKind.Utc);
            
            // Convert timezone: POS hiển thị UTC+7 nhưng database lưu UTC+0
            var utcOffset = TimeSpan.FromHours(-7);
            var dataReceivedMonthStart = DateTime.SpecifyKind(fromDate.Date.Add(utcOffset), DateTimeKind.Utc);
            var dataReceivedMonthEnd = DateTime.SpecifyKind(toDate.Date.AddDays(1).Add(utcOffset), DateTimeKind.Utc);

            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("🔍 DEBUG THÁNG 5/2024");
            _logger.LogInformation("═══════════════════════════════════════════════════════════");
            _logger.LogInformation("Khoảng thời gian (UTC+7): {FromDate} đến {ToDate}", fromDate, toDate);
            _logger.LogInformation("Khoảng thời gian (UTC+0): {FromDate} đến {ToDate}", dataReceivedMonthStart, dataReceivedMonthEnd);

            // 1. Tổng số orders trong tháng 5/2024
            var totalOrdersInMay = await _dbContext.Orders
                .Where(o => o.InsertedAt >= dataReceivedMonthStart && o.InsertedAt < dataReceivedMonthEnd)
                .CountAsync();
            _logger.LogInformation("1. Tổng số orders trong tháng 5/2024: {Count}", totalOrdersInMay);

            // 2. Số orders có OrderSourcesName = "Zalo"
            var ordersWithZalo = await _dbContext.Orders
                .Where(o => o.InsertedAt >= dataReceivedMonthStart && o.InsertedAt < dataReceivedMonthEnd
                    && o.OrderSourcesName != null && EF.Functions.Like(o.OrderSourcesName, "%Zalo%"))
                .CountAsync();
            _logger.LogInformation("2. Số orders có OrderSourcesName chứa 'Zalo': {Count}", ordersWithZalo);

            // 3. Số orders đã xác nhận (NewStatus = 1) trong tháng 5/2024
            var confirmedOrdersInMay = await (
                from history in _dbContext.OrderStatusHistories
                join order in _dbContext.Orders on history.OrderId equals order.Id
                where history.NewStatus == 1
                    && history.UpdatedAt >= dataReceivedMonthStart
                    && history.UpdatedAt < dataReceivedMonthEnd
                    && order.OrderSourcesName != null
                    && EF.Functions.Like(order.OrderSourcesName, "%Zalo%")
                select order.Id
            )
            .Distinct()
            .CountAsync();
            _logger.LogInformation("3. Số orders đã xác nhận (NewStatus=1) và có OrderSourcesName='Zalo': {Count}", confirmedOrdersInMay);

            // 4. Lấy danh sách orders đã xác nhận
            var confirmedOrdersQuery = await (
                from history in _dbContext.OrderStatusHistories
                join order in _dbContext.Orders on history.OrderId equals order.Id
                where history.NewStatus == 1
                    && history.UpdatedAt >= dataReceivedMonthStart
                    && history.UpdatedAt < dataReceivedMonthEnd
                    && order.OrderSourcesName != null
                    && EF.Functions.Like(order.OrderSourcesName, "%Zalo%")
                select new
                {
                    OrderId = order.Id,
                    Order = order,
                    ConfirmedAt = history.UpdatedAt
                }
            )
            .GroupBy(x => x.OrderId)
            .Select(g => g.OrderByDescending(x => x.ConfirmedAt).First())
            .ToListAsync();

            _logger.LogInformation("4. Số confirmed orders (sau group): {Count}", confirmedOrdersQuery.Count);

            // 5. Số orders có status = 3 (Đã nhận)
            var ordersStatus3 = confirmedOrdersQuery
                .Where(x => x.Order.Status == 3)
                .Select(x => x.Order)
                .ToList();
            _logger.LogInformation("5. Số orders có status = 3 (Đã nhận): {Count}", ordersStatus3.Count);

            // 6. Lấy Order IDs
            var orderIds = ordersStatus3.Select(o => o.Id).ToList();
            _logger.LogInformation("6. Order IDs để query order items (10 đầu tiên): {OrderIds}", 
                string.Join(", ", orderIds.Take(10)));

            // 7. Query order items
            var orderItems = await _dbContext.OrderItems
                .Where(oi => orderIds.Contains(oi.OrderId))
                .ToListAsync();
            _logger.LogInformation("7. Số order items tìm thấy: {Count}", orderItems.Count);

            // 8. Group order items theo OrderId
            var orderItemsByOrderId = orderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());
            _logger.LogInformation("8. Số orders có order items: {Count}", orderItemsByOrderId.Count);

            // 9. Kiểm tra orders không có order items
            var ordersWithoutItems = ordersStatus3
                .Where(o => !orderItemsByOrderId.ContainsKey(o.Id))
                .ToList();
            _logger.LogInformation("9. Số orders KHÔNG có order items: {Count}", ordersWithoutItems.Count);

            if (ordersWithoutItems.Count > 0)
            {
                _logger.LogInformation("   Ví dụ 10 orders không có order items:");
                foreach (var order in ordersWithoutItems.Take(10))
                {
                    _logger.LogInformation("     - OrderId={OrderId}, OrderSourcesName={Name}", 
                        order.Id, order.OrderSourcesName);
                    
                    // Kiểm tra xem có order items nào với OrderId này không
                    var itemsForThisOrder = await _dbContext.OrderItems
                        .Where(oi => oi.OrderId == order.Id)
                        .CountAsync();
                    _logger.LogInformation("       → Query trực tiếp OrderId={OrderId}: {Count} items", order.Id, itemsForThisOrder);
                }
            }

            // 10. Kiểm tra sample order items trong database
            var sampleOrderItems = await _dbContext.OrderItems
                .Take(10)
                .Select(oi => new { oi.OrderId, oi.Id, oi.ProductId })
                .ToListAsync();
            _logger.LogInformation("10. Ví dụ 10 order items đầu tiên trong database:");
            foreach (var item in sampleOrderItems)
            {
                _logger.LogInformation("     - OrderItem ID={ItemId}, OrderId={OrderId}, ProductId={ProductId}", 
                    item.Id, item.OrderId, item.ProductId);
            }

            // 11. Kiểm tra orders có TotalPrice > 1,500,000 và có >= 3 sản phẩm
            const decimal minTotalAmount = 1500000m;
            const string shippingFeeProductId = "673fd61b-8e18-47ee-a2e0-ef63eadea162";
            
            var ltCount = 0;
            var ltDetails = new List<object>();
            
            foreach (var order in ordersStatus3)
            {
                if (order.TotalPrice <= minTotalAmount) continue;
                
                if (!orderItemsByOrderId.TryGetValue(order.Id, out var items) || items.Count == 0) continue;
                
                // Check shipping fee
                var hasShippingFee = items.Any(oi =>
                    !string.IsNullOrEmpty(oi.ProductId) &&
                    oi.ProductId.Equals(shippingFeeProductId, StringComparison.OrdinalIgnoreCase));
                if (hasShippingFee) continue;
                
                // Count product_id
                var productIds = items
                    .Where(oi => !string.IsNullOrEmpty(oi.ProductId))
                    .Select(oi => oi.ProductId!)
                    .Distinct()
                    .ToList();
                
                if (productIds.Count >= 3)
                {
                    ltCount++;
                    ltDetails.Add(new
                    {
                        OrderId = order.Id,
                        TotalPrice = order.TotalPrice,
                        ProductCount = productIds.Count,
                        ProductIds = productIds.Take(10).ToList()
                    });
                }
            }
            
            _logger.LogInformation("11. Số orders thỏa mãn điều kiện LT: {Count}", ltCount);

            return Ok(new
            {
                Month = "5/2024",
                FromDate = fromDate,
                ToDate = toDate,
                TotalOrders = totalOrdersInMay,
                OrdersWithZalo = ordersWithZalo,
                ConfirmedOrders = confirmedOrdersInMay,
                OrdersStatus3 = ordersStatus3.Count,
                OrderItemsFound = orderItems.Count,
                OrdersWithItems = orderItemsByOrderId.Count,
                OrdersWithoutItems = ordersWithoutItems.Count,
                LtCount = ltCount,
                LtDetails = ltDetails.Take(20).ToList(),
                SampleOrderItems = sampleOrderItems,
                OrdersWithoutItemsDetails = ordersWithoutItems.Take(10).Select(o => new
                {
                    OrderId = o.Id,
                    OrderSourcesName = o.OrderSourcesName,
                    Status = o.Status,
                    TotalPrice = o.TotalPrice
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi debug tháng 5/2024: {Message}", ex.Message);
            return StatusCode(500, new { Error = ex.Message, StackTrace = ex.StackTrace });
        }
    }

    /// <summary>
    /// Lấy danh sách sản phẩm từ product_variations (is_composite = 0) và join với products để lấy tên sản phẩm
    /// </summary>
    [HttpGet("products")]
    public async Task<IActionResult> GetProducts([FromQuery] bool filterComposite = true)
    {
        try
        {
            _logger.LogInformation("🔍 [GetProducts] Bắt đầu lấy danh sách sản phẩm...");
            
            // Kiểm tra database connection
            try
            {
                _logger.LogInformation("🔍 [GetProducts] Đang kiểm tra database connection...");
                var canConnect = await _dbContext.Database.CanConnectAsync();
                if (!canConnect)
                {
                    _logger.LogError("❌ [GetProducts] Không thể kết nối database!");
                    return StatusCode(500, new { Error = "Không thể kết nối database" });
                }
                _logger.LogInformation("✅ [GetProducts] Database connection OK");
            }
            catch (Exception dbEx)
            {
                _logger.LogError(dbEx, "❌ [GetProducts] Lỗi khi kiểm tra database connection: {Message}", dbEx.Message);
                return StatusCode(500, new { Error = $"Lỗi database connection: {dbEx.Message}" });
            }
            
            // Query từ product_variations + products.
            // - filterComposite=true: chỉ lấy p.is_composite = 0 và pv.is_composite = 0
            // - filterComposite=false: lấy tất cả để cấu hình thuốc thay thế
            _logger.LogInformation("🔍 [GetProducts] Đang query từ product_variations...");
            List<ProductVariation> variations;
            try
            {
                IQueryable<ProductVariation> query = (
                    from pv in _dbContext.ProductVariations
                    join p in _dbContext.Products on pv.ProductId equals p.Id
                    where !string.IsNullOrEmpty(p.Name)
                    orderby p.Name, pv.Name
                    select pv
                );

                if (filterComposite)
                {
                    query = (
                        from pv in _dbContext.ProductVariations
                        join p in _dbContext.Products on pv.ProductId equals p.Id
                        where !string.IsNullOrEmpty(p.Name)
                            && p.IsComposite == 0
                            && pv.IsComposite == 0
                            && pv.IsLocked == 0
                        orderby p.Name, pv.Name
                        select pv
                    );
                }

                variations = await (
                    query
                ).ToListAsync();
                
                _logger.LogInformation("✅ [GetProducts] Đã load {Count} variations (filterComposite={FilterComposite})", variations.Count, filterComposite);
            }
            catch (Exception queryEx)
            {
                _logger.LogError(queryEx, "❌ [GetProducts] Lỗi khi query database: {Message}", queryEx.Message);
                _logger.LogError(queryEx, "❌ [GetProducts] StackTrace: {StackTrace}", queryEx.StackTrace);
                if (queryEx.InnerException != null)
                {
                    _logger.LogError(queryEx.InnerException, "❌ [GetProducts] InnerException: {Message}", queryEx.InnerException.Message);
                }
                return StatusCode(500, new { 
                    Error = $"Lỗi khi query database: {queryEx.Message}",
                    StackTrace = queryEx.StackTrace,
                    InnerException = queryEx.InnerException?.Message
                });
            }
            
            _logger.LogInformation("✅ [GetProducts] Đã load {Count} variations từ database", variations.Count);

            // Load products tương ứng để lấy thông tin product
            var productIds = variations.Select(v => v.ProductId).Distinct().ToList();
            var products = productIds.Count > 0
                ? await _dbContext.Products
                    .Where(p => productIds.Contains(p.Id))
                    .ToListAsync()
                : new List<Product>();
            
            var productsById = products.ToDictionary(p => p.Id);
            
            _logger.LogInformation("✅ [GetProducts] Đã load {Count} products cho {Count} variations", products.Count, variations.Count);
            
            // Group variations theo ProductId
            var variationsByProductId = variations
                .GroupBy(v => v.ProductId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Map variations thành products với giá từ product_variations.retail_price
            // Group theo ProductId để tạo danh sách products với variations
            var productsWithPrice = variations
                .GroupBy(v => v.ProductId)
                .Select(g => {
                    var productId = g.Key;
                    var productVariations = g.ToList();
                    var product = productsById.TryGetValue(productId, out var p) ? p : null;
                    
                    // Lấy tất cả variations của product này
                    var variationsList = productVariations
                        .Select(v => (object)new
                        {
                            Id = v.Id,
                            Name = v.Name,
                            Price = v.RetailPrice // Lấy giá từ product_variations.retail_price
                        }).ToList();
                    
                    // Lấy giá từ variation đầu tiên (hoặc 0 nếu không có variations)
                    var firstPrice = productVariations.Count > 0
                        ? productVariations.First().RetailPrice
                        : 0m;
                    
                    return new
                    {
                        Id = productId,
                        Name = product?.Name ?? "N/A",
                        // Mã sản phẩm hiển thị: ưu tiên custom_id, fallback sang display_id
                        Code = product?.CustomId ?? product?.DisplayId,
                        ProductId = productId,
                        Price = firstPrice, // Giá từ product_variations.retail_price
                        Variations = variationsList
                    };
                })
                .OrderBy(p => p.Name)
                .ToList();

            return Ok(new
            {
                Products = productsWithPrice
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy danh sách sản phẩm: {Message}, StackTrace: {StackTrace}, InnerException: {InnerException}", 
                ex.Message, ex.StackTrace, ex.InnerException?.Message);
            return StatusCode(500, new { Error = ex.Message, StackTrace = ex.StackTrace, InnerException = ex.InnerException?.Message });
        }
    }

    /// <summary>
    /// Tạo bảng audit_logs trong database
    /// </summary>
    [HttpPost("create-audit-logs-table")]
    public async Task<IActionResult> CreateAuditLogsTable()
    {
        try
        {
            var sqlScript = @"
DROP TABLE IF EXISTS `audit_logs`;
CREATE TABLE `audit_logs` (
  `id` BIGINT(20) UNSIGNED NOT NULL AUTO_INCREMENT,
  `user_id` VARCHAR(64) DEFAULT NULL COMMENT 'ID người dùng (nếu có)',
  `user_name` VARCHAR(255) DEFAULT NULL COMMENT 'Tên người dùng (nếu có)',
  `action` VARCHAR(100) NOT NULL COMMENT 'Hành động: VIEW_REPORT, SAVE_COMBO, EXPORT_EXCEL, etc.',
  `resource` VARCHAR(255) DEFAULT NULL COMMENT 'Tài nguyên: API endpoint, page name',
  `ip_address` VARCHAR(45) DEFAULT NULL COMMENT 'Địa chỉ IP',
  `user_agent` VARCHAR(512) DEFAULT NULL COMMENT 'User Agent của browser',
  `request_method` VARCHAR(10) DEFAULT NULL COMMENT 'HTTP Method: GET, POST, PUT, DELETE',
  `request_path` VARCHAR(512) DEFAULT NULL COMMENT 'Đường dẫn request',
  `status_code` INT(11) DEFAULT NULL COMMENT 'HTTP Status Code',
  `status` VARCHAR(50) NOT NULL DEFAULT 'SUCCESS' COMMENT 'Trạng thái: SUCCESS, FAILED, ERROR',
  `error_message` TEXT DEFAULT NULL COMMENT 'Thông báo lỗi (nếu có)',
  `details` TEXT DEFAULT NULL COMMENT 'Chi tiết bổ sung (JSON hoặc text)',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Thời gian tạo',
  PRIMARY KEY (`id`),
  KEY `idx_action` (`action`),
  KEY `idx_user_id` (`user_id`),
  KEY `idx_created_at` (`created_at`),
  KEY `idx_status` (`status`),
  KEY `idx_resource` (`resource`),
  KEY `idx_ip_address` (`ip_address`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Bảng lưu audit log các thao tác của người dùng';
";
            await _dbContext.Database.ExecuteSqlRawAsync(sqlScript);
            _logger.LogInformation("✅ Bảng audit_logs đã được tạo thành công!");
            return Ok(new { Success = true, Message = "Bảng audit_logs đã được tạo thành công!" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi tạo bảng audit_logs: {Message}", ex.Message);
            return StatusCode(500, new { Success = false, Message = $"Lỗi khi tạo bảng audit_logs: {ex.Message}", Error = ex.ToString() });
        }
    }

    /// <summary>
    /// Lấy audit logs mới nhất để kiểm tra nhanh (admin/debug)
    /// </summary>
    [HttpGet("audit-logs")]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] int limit = 200,
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 1000);

            var query = _dbContext.AuditLogs.AsQueryable();

            // Filter theo fromDate nếu có
            if (!string.IsNullOrEmpty(fromDate) && DateTime.TryParse(fromDate, out var fromDateParsed))
            {
                query = query.Where(x => x.CreatedAt >= fromDateParsed);
            }

            // Filter theo toDate nếu có
            if (!string.IsNullOrEmpty(toDate) && DateTime.TryParse(toDate, out var toDateParsed))
            {
                // Thêm 1 ngày để bao gồm cả ngày cuối cùng
                toDateParsed = toDateParsed.AddDays(1);
                query = query.Where(x => x.CreatedAt < toDateParsed);
            }

            var logs = await query
                .OrderByDescending(x => x.CreatedAt)
                .Take(limit)
                .Select(x => new
                {
                    x.Id,
                    x.CreatedAt,
                    x.UserId,
                    x.UserName,
                    x.Action,
                    x.Resource,
                    x.IpAddress,
                    x.UserAgent,
                    x.RequestMethod,
                    x.RequestPath,
                    x.StatusCode,
                    x.Status,
                    x.ErrorMessage,
                    x.Details
                })
                .ToListAsync();

            return Ok(new { logs });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi lấy audit logs: {Message}", ex.Message);
            return StatusCode(500, new { error = ex.Message, stackTrace = ex.StackTrace, innerException = ex.InnerException?.Message });
        }
    }

    /// <summary>
    /// Tạo bảng combo trong database
    /// </summary>
    [HttpPost("create-combo-table")]
    public async Task<IActionResult> CreateComboTable()
    {
        try
        {
            var sqlScript = @"
DROP TABLE IF EXISTS `combo`;
CREATE TABLE `combo` (
  `id` BIGINT(20) UNSIGNED NOT NULL AUTO_INCREMENT,
  `combo_name` VARCHAR(255) NOT NULL COMMENT 'Tên combo',
  `product_id` VARCHAR(64) DEFAULT NULL COMMENT 'ID sản phẩm',
  `variation_id` VARCHAR(64) DEFAULT NULL COMMENT 'ID variation (nếu có)',
  `product_name` VARCHAR(512) NOT NULL COMMENT 'Tên sản phẩm',
  `unit_price` DECIMAL(18,4) NOT NULL DEFAULT 0.0000 COMMENT 'Giá đơn vị',
  `quantity` INT(11) NOT NULL DEFAULT 1 COMMENT 'Số lượng',
  `amount` DECIMAL(18,4) NOT NULL DEFAULT 0.0000 COMMENT 'Thành tiền (unit_price * quantity)',
  `combo_price` DECIMAL(18,4) NOT NULL DEFAULT 0.0000 COMMENT 'Giá combo (tổng của tất cả thành tiền trong combo)',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Thời gian tạo',
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP COMMENT 'Thời gian cập nhật',
  PRIMARY KEY (`id`),
  KEY `idx_combo_name` (`combo_name`),
  KEY `idx_product_id` (`product_id`),
  KEY `idx_variation_id` (`variation_id`),
  CONSTRAINT `fk_combo_product` FOREIGN KEY (`product_id`) REFERENCES `products` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_combo_variation` FOREIGN KEY (`variation_id`) REFERENCES `product_variations` (`id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Bảng lưu cấu hình combo LT';
";

            await _dbContext.Database.ExecuteSqlRawAsync(sqlScript);

            _logger.LogInformation("✅ Bảng combo đã được tạo thành công!");

            return Ok(new
            {
                Success = true,
                Message = "Bảng combo đã được tạo thành công!"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi tạo bảng combo: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi tạo bảng combo: {ex.Message}",
                Error = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Lưu cấu hình combo vào database
    /// </summary>
    [HttpPost("save-combos")]
    public async Task<IActionResult> SaveCombos([FromBody] SaveCombosRequest request)
    {
        try
        {
            _logger.LogInformation("=== NHẬN REQUEST LƯU COMBO ===");
            _logger.LogInformation("Request null: {IsNull}", request == null);
            
            if (request == null)
            {
                _logger.LogWarning("Request body null");
                return BadRequest(new { Error = "Request body không hợp lệ" });
            }
            
            _logger.LogInformation("Combos null: {CombosNull}, Count: {Count}", 
                request.Combos == null, 
                request.Combos?.Count ?? 0);
            
            if (request.Combos == null || request.Combos.Count == 0)
            {
                _logger.LogWarning("Không có combo nào trong request");
                return BadRequest(new { Error = "Không có combo nào để lưu" });
            }

            // Log chi tiết từng combo
            for (int i = 0; i < request.Combos.Count; i++)
            {
                var combo = request.Combos[i];
                _logger.LogInformation("Combo {Index}: Id={Id}, Name={Name}, ProductsCount={ProductsCount}", 
                    i + 1, 
                    combo.Id, 
                    combo.Name ?? "null", 
                    combo.Products?.Count ?? 0);
                
                if (combo.Products != null)
                {
                    for (int j = 0; j < combo.Products.Count; j++)
                    {
                        var product = combo.Products[j];
                        _logger.LogInformation("  Product {ProductIndex}: ProductId={ProductId}, VariationId={VariationId}, MinQuantity={MinQuantity}", 
                            j + 1, 
                            product.ProductId ?? "null", 
                            product.VariationId ?? "null", 
                            product.MinQuantity);
                    }
                }
            }

            var comboType = request.ComboType ?? "LT"; // Mặc định là 'LT'
            _logger.LogInformation("Đang lưu {Count} combo vào database với comboType={ComboType}...", request.Combos.Count, comboType);

            // Nếu comboType = 'LT_1_2', lưu vào bảng combo1_2
            bool isLt12 = !string.IsNullOrEmpty(comboType) && comboType.Trim().Equals("LT_1_2", StringComparison.OrdinalIgnoreCase);
            _logger.LogInformation("🔍 [SaveCombos] isLt12={IsLt12}, comboType='{ComboType}'", isLt12, comboType);
            
            if (isLt12)
            {
                // Xóa tất cả combo cũ trong bảng combo1_2
                await _dbContext.Database.ExecuteSqlRawAsync("DELETE FROM combo1_2");
            }
            else
            {
                // Xóa tất cả combo cũ có cùng comboType trong bảng combo
                await _dbContext.Database.ExecuteSqlRawAsync("DELETE FROM combo WHERE combo_type = {0} OR combo_type IS NULL", comboType);
            }

            // Lưu từng combo và các sản phẩm trong combo
            foreach (var combo in request.Combos)
            {
                if (combo.Products == null || combo.Products.Count == 0)
                {
                    _logger.LogWarning("Combo '{ComboName}' (Id={ComboId}) không có sản phẩm, bỏ qua", 
                        combo.Name ?? "null", combo.Id);
                    continue;
                }
                
                // Kiểm tra xem combo có ít nhất 1 sản phẩm hợp lệ (có productId)
                var validProducts = combo.Products.Where(p => !string.IsNullOrEmpty(p.ProductId)).ToList();
                if (validProducts.Count == 0)
                {
                    _logger.LogWarning("Combo '{ComboName}' (Id={ComboId}) không có sản phẩm hợp lệ (productId rỗng), bỏ qua", 
                        combo.Name ?? "null", combo.Id);
                    continue;
                }
                
                // DEBUG: Kiểm tra duplicate products
                var duplicateProducts = validProducts
                    .GroupBy(p => new { p.ProductId, p.VariationId })
                    .Where(g => g.Count() > 1)
                    .ToList();
                
                if (duplicateProducts.Any())
                {
                    _logger.LogWarning("⚠️ Combo '{ComboName}' có {DuplicateCount} sản phẩm bị duplicate:", 
                        combo.Name, duplicateProducts.Count);
                    foreach (var dup in duplicateProducts)
                    {
                        _logger.LogWarning("  - ProductId={ProductId}, VariationId={VariationId}, Count={Count}", 
                            dup.Key.ProductId, dup.Key.VariationId ?? "null", dup.Count());
                    }
                    
                    // Loại bỏ duplicate - chỉ giữ lại sản phẩm đầu tiên
                    validProducts = validProducts
                        .GroupBy(p => new { p.ProductId, p.VariationId })
                        .Select(g => g.First())
                        .ToList();
                    
                    _logger.LogInformation("✅ Đã loại bỏ duplicate, còn lại {Count} sản phẩm", validProducts.Count);
                }
                
                // Cập nhật lại combo.Products với danh sách đã loại bỏ duplicate
                combo.Products = validProducts;

                // Tính tổng giá combo trước
                decimal comboTotalPrice = 0;
                var comboItems = new List<Combo>();

                // Bước 1: Tính tổng giá combo
                foreach (var product in combo.Products)
                {
                    if (string.IsNullOrEmpty(product.ProductId)) continue;

                    // Lấy thông tin sản phẩm từ database
                    var dbProduct = await _dbContext.Products
                        .Include(p => p.Variations)
                        .FirstOrDefaultAsync(p => p.Id == product.ProductId);

                    if (dbProduct == null) continue;

                    decimal unitPrice = 0;

                    if (!string.IsNullOrEmpty(product.VariationId))
                    {
                        var variation = dbProduct.Variations?.FirstOrDefault(v => v.Id == product.VariationId);
                        if (variation != null)
                        {
                            unitPrice = variation.RetailPrice;
                        }
                    }
                    else
                    {
                        // Nếu không có variation, lấy giá từ variation đầu tiên
                        var firstVariation = dbProduct.Variations?.FirstOrDefault();
                        if (firstVariation != null)
                        {
                            unitPrice = firstVariation.RetailPrice;
                        }
                    }

                    if (unitPrice == 0) continue;

                    int quantity = product.MinQuantity;
                    decimal amount = unitPrice * quantity;
                    comboTotalPrice += amount;
                }

                // Bước 2: Tạo các combo items với combo_price đã tính
                foreach (var product in combo.Products)
                {
                    if (string.IsNullOrEmpty(product.ProductId)) continue;

                    // Lấy thông tin sản phẩm từ database
                    var dbProduct = await _dbContext.Products
                        .Include(p => p.Variations)
                        .FirstOrDefaultAsync(p => p.Id == product.ProductId);

                    if (dbProduct == null) continue;

                    string productName = dbProduct.Name;
                    decimal unitPrice = 0;
                    string? variationId = null;

                    if (!string.IsNullOrEmpty(product.VariationId))
                    {
                        var variation = dbProduct.Variations?.FirstOrDefault(v => v.Id == product.VariationId);
                        if (variation != null)
                        {
                            variationId = variation.Id;
                            productName = $"{dbProduct.Name} - {variation.Name}";
                            unitPrice = variation.RetailPrice;
                        }
                    }
                    else
                    {
                        // Nếu không có variation, lấy giá từ variation đầu tiên
                        var firstVariation = dbProduct.Variations?.FirstOrDefault();
                        if (firstVariation != null)
                        {
                            unitPrice = firstVariation.RetailPrice;
                        }
                    }

                    if (unitPrice == 0) continue;

                    int quantity = product.MinQuantity;
                    decimal amount = unitPrice * quantity;

                    // Nếu comboType = 'LT_1_2', lưu vào bảng combo1_2
                    bool isLt12Save = !string.IsNullOrEmpty(comboType) && comboType.Trim().Equals("LT_1_2", StringComparison.OrdinalIgnoreCase);
                    if (isLt12Save)
                    {
                        var comboItem = new Combo1_2
                        {
                            ComboName = combo.Name,
                            ProductId = product.ProductId,
                            VariationId = variationId,
                            ProductName = productName,
                            UnitPrice = unitPrice,
                            Quantity = quantity,
                            Amount = amount,
                            ComboPrice = comboTotalPrice, // Tổng giá của toàn bộ combo
                            CreatedAt = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow
                        };

                        _dbContext.Combo1_2s.Add(comboItem);
                    }
                    else
                    {
                        var comboItem = new Combo
                        {
                            ComboName = combo.Name,
                            ProductId = product.ProductId,
                            VariationId = variationId,
                            ProductName = productName,
                            UnitPrice = unitPrice,
                            Quantity = quantity,
                            Amount = amount,
                            ComboPrice = comboTotalPrice, // Tổng giá của toàn bộ combo
                            ComboType = comboType, // 'LT' hoặc null
                            CreatedAt = DateTime.UtcNow,
                            UpdatedAt = DateTime.UtcNow
                        };

                        _dbContext.Combos.Add(comboItem);
                    }
                }
                
                _logger.LogInformation("✅ Đã lưu combo '{ComboName}' với {ItemCount} items vào database", 
                    combo.Name, comboItems.Count);
            }

            await _dbContext.SaveChangesAsync();

            _logger.LogInformation("✅ Đã lưu tất cả combo vào database thành công!");

            return Ok(new
            {
                Success = true,
                Message = $"Đã lưu {request.Combos.Count} combo vào database",
                Count = request.Combos.Count
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi lưu combo vào database: {Message}", ex.Message);
            _logger.LogError(ex, "❌ StackTrace: {StackTrace}", ex.StackTrace);
            _logger.LogError(ex, "❌ InnerException: {InnerException}", ex.InnerException?.Message);
            
            // Trả về BadRequest nếu là lỗi validation/deserialization
            if (ex is System.Text.Json.JsonException || ex.Message.Contains("deserializ") || ex.Message.Contains("JSON"))
            {
                _logger.LogWarning("Lỗi JSON deserialization - có thể do format dữ liệu không đúng");
                return BadRequest(new
                {
                    Success = false,
                    Message = $"Lỗi khi parse dữ liệu combo: {ex.Message}",
                    Error = ex.Message
                });
            }
            
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi lưu combo: {ex.Message}",
                Error = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Xóa một combo cụ thể (theo comboId hoặc comboName)
    /// </summary>
    [HttpDelete("combos/{comboId}")]
    public async Task<IActionResult> DeleteCombo([FromRoute] long comboId, [FromQuery] string? comboName = null, [FromQuery] string? comboType = null)
    {
        try
        {
            // Debug: Log tất cả query parameters
            _logger.LogInformation("🔍 [DeleteCombo] Query parameters - comboId={ComboId}, comboName='{ComboName}', comboType='{ComboType}'", comboId, comboName ?? "NULL", comboType ?? "NULL");
            _logger.LogInformation("🔍 [DeleteCombo] Request.QueryString: {QueryString}", Request.QueryString.ToString());
            
            var type = comboType ?? "LT";
            bool isLt12Delete = !string.IsNullOrEmpty(type) && type.Trim().Equals("LT_1_2", StringComparison.OrdinalIgnoreCase);
            _logger.LogInformation("🗑️ [DeleteCombo] Bắt đầu xóa combo với Id={ComboId}, ComboName={ComboName}, ComboType={ComboType}, isLt12={IsLt12}", comboId, comboName, type, isLt12Delete);
            
            // Debug: Log tất cả combo1_2 để kiểm tra
            if (isLt12Delete)
            {
                var allCombosLT12 = await _dbContext.Combo1_2s.Select(c => new { c.Id, c.ComboName }).ToListAsync();
                _logger.LogInformation("🔍 [DeleteCombo] Tất cả combo1_2 trong DB: {Combos}", string.Join(", ", allCombosLT12.Select(c => $"Id={c.Id}, Name={c.ComboName}")));
            }
            
            string? targetComboName = null;
            
            // Nếu comboType = 'LT_1_2', xóa từ bảng combo1_2
            if (isLt12Delete)
            {
                // Debug: Log tất cả combo1_2 để kiểm tra
                var allCombosLT12 = await _dbContext.Combo1_2s.Select(c => new { c.Id, c.ComboName }).ToListAsync();
                _logger.LogInformation("🔍 [DeleteCombo] Tất cả combo1_2 trong DB: {Combos}", string.Join(", ", allCombosLT12.Select(c => $"Id={c.Id}, Name='{c.ComboName}'")));
                
                Combo1_2? comboToDeleteLT12 = null;
                
                // Thử tìm theo Id trước (giống như phần LT)
                if (comboId > 0)
                {
                    comboToDeleteLT12 = await _dbContext.Combo1_2s
                        .FirstOrDefaultAsync(c => c.Id == comboId);
                }
                
                // Nếu không tìm thấy theo Id, thử tìm theo ComboName (nếu có) - giống như phần LT
                if (comboToDeleteLT12 == null && !string.IsNullOrEmpty(comboName))
                {
                    comboToDeleteLT12 = await _dbContext.Combo1_2s
                        .FirstOrDefaultAsync(c => c.ComboName == comboName);
                    if (comboToDeleteLT12 != null)
                    {
                        targetComboName = comboName;
                        _logger.LogInformation("🔍 [DeleteCombo] Tìm thấy combo1_2 theo ComboName '{ComboName}'", comboName);
                    }
                }
                
                // Nếu vẫn không tìm thấy, trả về NotFound
                if (comboToDeleteLT12 == null)
                {
                    _logger.LogWarning("⚠️ [DeleteCombo] Không tìm thấy combo1_2 với Id={ComboId} hoặc ComboName={ComboName}", comboId, comboName);
                    return NotFound(new { Success = false, Message = $"Không tìm thấy combo1_2 với Id={comboId}" + (!string.IsNullOrEmpty(comboName) ? $" hoặc ComboName={comboName}" : "") });
                }
                
                // Lấy ComboName từ combo tìm được (giống như phần LT)
                targetComboName = comboToDeleteLT12.ComboName;
                
                // Nếu vẫn không tìm thấy, trả về NotFound
                if (string.IsNullOrEmpty(targetComboName))
                {
                    _logger.LogWarning("⚠️ [DeleteCombo] Không tìm thấy combo1_2 với Id={ComboId} hoặc ComboName={ComboName}", comboId, comboName);
                    return NotFound(new { Success = false, Message = $"Không tìm thấy combo1_2 với Id={comboId}" + (!string.IsNullOrEmpty(comboName) ? $" hoặc ComboName={comboName}" : "") });
                }
                
                _logger.LogInformation("🔍 [DeleteCombo] Tìm thấy combo1_2 '{ComboName}', đang xóa tất cả items...", targetComboName);
                
                // Xóa tất cả items có cùng ComboName từ bảng combo1_2
                var itemsToDeleteLT12 = await _dbContext.Combo1_2s
                    .Where(c => c.ComboName == targetComboName)
                    .ToListAsync();
                
                _dbContext.Combo1_2s.RemoveRange(itemsToDeleteLT12);
                await _dbContext.SaveChangesAsync();
                
                _logger.LogInformation("✅ [DeleteCombo] Đã xóa {Count} items của combo '{ComboName}' từ combo1_2", itemsToDeleteLT12.Count, targetComboName);
                
                return Ok(new
                {
                    Success = true,
                    Message = $"Đã xóa combo '{targetComboName}' thành công từ combo1_2",
                    DeletedCount = itemsToDeleteLT12.Count
                });
            }
            
            // Nếu comboType = 'LT' hoặc null, xóa từ bảng combo
            Combo? comboToDelete = null;
            
            // Thử tìm theo Id trước
            if (comboId > 0)
            {
                comboToDelete = await _dbContext.Combos
                    .FirstOrDefaultAsync(c => c.Id == comboId);
            }
            
            // Nếu không tìm thấy theo Id, thử tìm theo ComboName (nếu có)
            if (comboToDelete == null && !string.IsNullOrEmpty(comboName))
            {
                comboToDelete = await _dbContext.Combos
                    .FirstOrDefaultAsync(c => c.ComboName == comboName);
                if (comboToDelete != null)
                {
                    targetComboName = comboName;
                    _logger.LogInformation("🔍 [DeleteCombo] Tìm thấy combo theo ComboName '{ComboName}'", comboName);
                }
            }
            
            // Nếu vẫn không tìm thấy, trả về NotFound
            if (comboToDelete == null)
            {
                _logger.LogWarning("⚠️ [DeleteCombo] Không tìm thấy combo với Id={ComboId} hoặc ComboName={ComboName}", comboId, comboName);
                return NotFound(new { Success = false, Message = $"Không tìm thấy combo với Id={comboId}" + (!string.IsNullOrEmpty(comboName) ? $" hoặc ComboName={comboName}" : "") });
            }
            
            // Lấy ComboName từ combo tìm được
            targetComboName = comboToDelete.ComboName;
            _logger.LogInformation("🔍 [DeleteCombo] Tìm thấy combo '{ComboName}', đang xóa tất cả items...", targetComboName);
            
            // Xóa tất cả items có cùng ComboName từ bảng combo
            var itemsToDelete = await _dbContext.Combos
                .Where(c => c.ComboName == targetComboName)
                .ToListAsync();
            
            _dbContext.Combos.RemoveRange(itemsToDelete);
            await _dbContext.SaveChangesAsync();
            
            _logger.LogInformation("✅ [DeleteCombo] Đã xóa {Count} items của combo '{ComboName}' từ combo", itemsToDelete.Count, targetComboName);
            
            return Ok(new
            {
                Success = true,
                Message = $"Đã xóa combo '{targetComboName}' thành công từ combo",
                DeletedCount = itemsToDelete.Count
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DeleteCombo] Lỗi khi xóa combo: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi xóa combo: {ex.Message}",
                Error = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Lấy cấu hình combo từ database
    /// </summary>
    [HttpGet("combos")]
    public async Task<IActionResult> GetCombos([FromQuery] string? comboType = null)
    {
        try
        {
            _logger.LogInformation("🔍 [GetCombos] Bắt đầu lấy danh sách combo từ database... comboType='{ComboType}'", comboType ?? "null");
            
            // Kiểm tra database connection
            try
            {
                _logger.LogInformation("🔍 [GetCombos] Đang kiểm tra database connection...");
                var canConnect = await _dbContext.Database.CanConnectAsync();
                if (!canConnect)
                {
                    _logger.LogError("❌ [GetCombos] Không thể kết nối database!");
                    return StatusCode(500, new { Error = "Không thể kết nối database" });
                }
                _logger.LogInformation("✅ [GetCombos] Database connection OK");
            }
            catch (Exception dbEx)
            {
                _logger.LogError(dbEx, "❌ [GetCombos] Lỗi khi kiểm tra database connection: {Message}", dbEx.Message);
                return StatusCode(500, new { Error = $"Lỗi database connection: {dbEx.Message}" });
            }
            
            // Nếu comboType = 'LT_1_2', query từ bảng combo1_2
            _logger.LogInformation("🔍 [GetCombos] comboType nhận được: '{ComboType}'", comboType ?? "null");
            if (!string.IsNullOrEmpty(comboType) && comboType.Equals("LT_1_2", StringComparison.OrdinalIgnoreCase))
            {
                List<Combo1_2> combosFromDbLT12;
                try
                {
                    combosFromDbLT12 = await _dbContext.Combo1_2s
                        .OrderBy(c => c.ComboName)
                        .ThenBy(c => c.Id)
                        .ToListAsync();
                    _logger.LogInformation("✅ [GetCombos] Query thành công từ combo1_2, đã load {Count} combo", combosFromDbLT12.Count);
                }
                catch (Exception queryEx)
                {
                    _logger.LogError(queryEx, "❌ [GetCombos] Lỗi khi query database combo1_2: {Message}", queryEx.Message);
                    return StatusCode(500, new { 
                        Error = $"Lỗi khi query database combo1_2: {queryEx.Message}",
                        StackTrace = queryEx.StackTrace,
                        InnerException = queryEx.InnerException?.Message
                    });
                }
                
                if (combosFromDbLT12.Count == 0)
                {
                    _logger.LogInformation("⚠️ [GetCombos] Không có combo nào trong combo1_2, trả về danh sách rỗng");
                    return Ok(new { Combos = new List<object>() });
                }

                // Nhóm theo combo_name
                var groupedCombos = combosFromDbLT12
                    .GroupBy(c => c.ComboName ?? "Unknown")
                    .Select(g => new
                    {
                        Id = g.First().Id,
                        Name = g.Key,
                        ComboPrice = g.First().ComboPrice,
                        Products = g.Select(c => new
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            ProductName = c.ProductName ?? "N/A",
                            UnitPrice = c.UnitPrice,
                            Quantity = c.Quantity,
                            Amount = c.Amount
                        }).ToList()
                    })
                    .ToList();

                _logger.LogInformation("✅ [GetCombos] Đã nhóm thành {Count} combo từ combo1_2", groupedCombos.Count);
                return Ok(new { Combos = groupedCombos });
            }
            
            // Nếu comboType = 'LT' hoặc null, query từ bảng combo
            List<Combo> combosFromDb;
            try
            {
                var query = _dbContext.Combos.AsQueryable();
                
                // Thử query với combo_type nếu cột tồn tại
                try
                {
                    // Mặc định chỉ lấy combo có comboType = 'LT' hoặc null
                    query = query.Where(c => c.ComboType == null || c.ComboType == "LT");
                    
                    combosFromDb = await query
                        .OrderBy(c => c.ComboName)
                        .ThenBy(c => c.Id)
                        .ToListAsync();
                    _logger.LogInformation("✅ [GetCombos] Query thành công từ combo với combo_type, đã load {Count} combo", combosFromDb.Count);
                }
                catch (Exception comboTypeEx)
                {
                    // Nếu lỗi do cột combo_type chưa tồn tại, query tất cả combos
                    _logger.LogWarning(comboTypeEx, "⚠️ [GetCombos] Lỗi khi query với combo_type (có thể cột chưa tồn tại), thử query tất cả: {Message}", comboTypeEx.Message);
                    combosFromDb = await _dbContext.Combos
                        .OrderBy(c => c.ComboName)
                        .ThenBy(c => c.Id)
                        .ToListAsync();
                    _logger.LogInformation("✅ [GetCombos] Query thành công từ combo (không filter combo_type), đã load {Count} combo", combosFromDb.Count);
                }
            }
            catch (Exception queryEx)
            {
                _logger.LogError(queryEx, "❌ [GetCombos] Lỗi khi query database combo: {Message}", queryEx.Message);
                return StatusCode(500, new { 
                    Error = $"Lỗi khi query database combo: {queryEx.Message}",
                    StackTrace = queryEx.StackTrace,
                    InnerException = queryEx.InnerException?.Message
                });
            }
            
            if (combosFromDb.Count == 0)
            {
                _logger.LogInformation("⚠️ [GetCombos] Không có combo nào trong database, trả về danh sách rỗng");
                return Ok(new { Combos = new List<object>() });
            }

            // Nhóm theo combo_name
            var groupedCombosLT = combosFromDb
                .GroupBy(c => c.ComboName ?? "Unknown")
                .Select(g => new
                {
                    Id = g.First().Id,
                    Name = g.Key,
                    ComboPrice = g.First().ComboPrice,
                    Products = g.Select(c => new
                    {
                        ProductId = c.ProductId ?? string.Empty,
                        VariationId = c.VariationId ?? string.Empty,
                        ProductName = c.ProductName ?? "N/A",
                        UnitPrice = c.UnitPrice,
                        Quantity = c.Quantity,
                        Amount = c.Amount
                    }).ToList()
                })
                .ToList();

            _logger.LogInformation("✅ [GetCombos] Đã nhóm thành {Count} combo từ combo", groupedCombosLT.Count);
            return Ok(new { Combos = groupedCombosLT });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [GetCombos] Lỗi khi lấy combo từ database: {Message}", ex.Message);
            _logger.LogError(ex, "❌ [GetCombos] StackTrace: {StackTrace}", ex.StackTrace);
            if (ex.InnerException != null)
            {
                _logger.LogError(ex.InnerException, "❌ [GetCombos] InnerException: {Message}", ex.InnerException.Message);
                _logger.LogError(ex.InnerException, "❌ [GetCombos] InnerException StackTrace: {StackTrace}", ex.InnerException.StackTrace);
            }
            return StatusCode(500, new { 
                Error = ex.Message, 
                StackTrace = ex.StackTrace, 
                InnerException = ex.InnerException?.Message,
                InnerStackTrace = ex.InnerException?.StackTrace
            });
        }
    }

    /// <summary>
    /// Endpoint để check IP address và thông tin client đang truy cập
    /// </summary>
    [HttpGet("check-ip")]
    public IActionResult CheckIp()
    {
        try
        {
            var ipAddress = GetClientIpAddress(HttpContext);
            var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();
            var forwardedFor = HttpContext.Request.Headers["X-Forwarded-For"].ToString();
            var realIp = HttpContext.Request.Headers["X-Real-IP"].ToString();
            
            return Ok(new
            {
                Success = true,
                IpAddress = ipAddress,
                RemoteIpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                ForwardedFor = forwardedFor,
                RealIp = realIp,
                UserAgent = userAgent,
                RequestPath = HttpContext.Request.Path.Value,
                RequestMethod = HttpContext.Request.Method,
                Headers = HttpContext.Request.Headers
                    .Where(h => h.Key.Contains("IP", StringComparison.OrdinalIgnoreCase) 
                             || h.Key.Contains("Forwarded", StringComparison.OrdinalIgnoreCase)
                             || h.Key.Contains("Real", StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(h => h.Key, h => h.Value.ToString())
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi check IP: {Message}", ex.Message);
            return StatusCode(500, new { Error = ex.Message });
        }
    }

    /// <summary>
    /// Lấy danh sách đơn hàng chi tiết với thông tin khách hàng, người tạo, người chăm sóc
    /// </summary>
    [HttpGet("order-details")]
    public async Task<IActionResult> GetOrderDetails(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? fromDayVn = null,
        [FromQuery] string? toDayVn = null,
        [FromQuery] string? creatorId = null,
        [FromQuery] string? customerName = null,
        [FromQuery] string? customerPhone = null,
        [FromQuery] string? creatorName = null,
        [FromQuery] string? careName = null,
        [FromQuery] bool excludeCombo = false, // Filter chỉ những đơn KHÔNG thuộc combo
        [FromQuery] bool zaloOnly = false, // Chỉ lấy đơn nguồn Zalo
        [FromQuery] bool useInsertedAtForDataReceived = true, // true: lọc theo orders.inserted_at; false: lọc theo lịch sử xác nhận
        [FromQuery] bool completedOnly = false, // true: chỉ đơn hoàn thành (status=5), khớp báo cáo hiệu suất; false: đã nhận (status=3)
        [FromQuery] string? filterLt = null, // Filter theo LT: 'LT_LE' hoặc 'LT_1_2'
        [FromQuery] string? filterLtReal = null, // Filter theo LT Real: '1', '2', '3', '4', '>4'
        [FromQuery] bool latestPerCustomer = false, // Lấy đơn mới nhất theo từng khách (status=3), bỏ lọc ngày
        [FromQuery] int limit = 500,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 200)
    {
        try
        {
            limit = Math.Clamp(limit, 1, 2000);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 2000);
            var totalCount = 0;
            List<Order> ordersWithIncludes;

            if (latestPerCustomer)
            {
                _logger.LogInformation("🔍 [GetOrderDetails] latestPerCustomer=true, creatorId={CreatorId}, page={Page}, pageSize={PageSize}", creatorId, page, pageSize);

                var latestStatus = completedOnly ? 5 : 3;
                var latestIdsQuery = _dbContext.Orders
                    .Where(o => o.Status == latestStatus && o.CustomerId != null)
                    .GroupBy(o => o.CustomerId!)
                    .Select(g => g
                        .OrderByDescending(o => o.InsertedAt)
                        .ThenByDescending(o => o.Id)
                        .Select(o => o.Id)
                        .FirstOrDefault());

                var latestBaseQuery = _dbContext.Orders
                    .Where(o => latestIdsQuery.Contains(o.Id))
                    .Where(o => o.Status == latestStatus)
                    .Include(o => o.Customer)
                    .Include(o => o.Creator)
                    .AsQueryable();

                if (!string.IsNullOrEmpty(creatorId))
                {
                    latestBaseQuery = latestBaseQuery.Where(o => o.CreatorId == creatorId);
                }
                if (zaloOnly)
                {
                    latestBaseQuery = latestBaseQuery.Where(o => o.OrderSourcesName != null && EF.Functions.Like(o.OrderSourcesName, "%Zalo%"));
                }
                if (!string.IsNullOrEmpty(creatorName))
                {
                    latestBaseQuery = latestBaseQuery.Where(o => o.Creator != null && EF.Functions.Like(o.Creator.Name, $"%{creatorName}%"));
                }

                if (!string.IsNullOrEmpty(customerName))
                {
                    latestBaseQuery = latestBaseQuery.Where(o => o.ShippingFullName != null && EF.Functions.Like(o.ShippingFullName, $"%{customerName}%"));
                }
                if (!string.IsNullOrEmpty(customerPhone))
                {
                    latestBaseQuery = latestBaseQuery.Where(o =>
                        (o.ShippingPhoneNumber != null && EF.Functions.Like(o.ShippingPhoneNumber, $"%{customerPhone}%")) ||
                        (o.OrderCode != null && EF.Functions.Like(o.OrderCode, $"%{customerPhone}%")));
                }

                totalCount = await latestBaseQuery.CountAsync();

                ordersWithIncludes = await latestBaseQuery
                    .OrderByDescending(o => o.InsertedAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();
            }
            else
            {
                if (TryParseVnWallCalendarRangeToUtc(fromDayVn, toDayVn, out var vnStart, out var vnEndEx))
                {
                    fromDate = vnStart;
                    toDate = vnEndEx;
                }
                else
                {
                    // Mặc định: 30 ngày gần nhất
                    if (!fromDate.HasValue)
                        fromDate = DateTime.UtcNow.AddDays(-30).Date;
                    if (!toDate.HasValue)
                        toDate = DateTime.UtcNow.Date.AddDays(1);
                }

                _logger.LogInformation("🔍 [GetOrderDetails] Lấy đơn hàng từ {FromDate} đến {ToDate}, creatorId={CreatorId}, excludeCombo={ExcludeCombo}, limit={Limit}", fromDate, toDate, creatorId, excludeCombo, limit);

                IQueryable<Order> query;
                var orderStatusFilter = completedOnly ? 5 : 3;
                if (useInsertedAtForDataReceived)
                {
                    query = _dbContext.Orders
                        .Where(o => o.InsertedAt >= fromDate.Value && o.InsertedAt < toDate.Value && o.Status == orderStatusFilter);
                }
                else
                {
                    var confirmedOrderIdsQuery = _dbContext.OrderStatusHistories
                        .Where(h => h.NewStatus == 1 && h.UpdatedAt >= fromDate.Value && h.UpdatedAt < toDate.Value)
                        .Select(h => h.OrderId)
                        .Distinct();

                    query = _dbContext.Orders
                        .Where(o => confirmedOrderIdsQuery.Contains(o.Id) && o.Status == orderStatusFilter);
                }

                query = query
                    .Include(o => o.Customer)
                    .Include(o => o.Creator)
                    .AsQueryable();

                // Filter theo creatorId (người tạo đơn)
                if (!string.IsNullOrEmpty(creatorId))
                {
                    // CreatorId là string, so sánh trực tiếp
                    query = query.Where(o => o.CreatorId == creatorId);
                }
                if (zaloOnly)
                {
                    query = query.Where(o => o.OrderSourcesName != null && EF.Functions.Like(o.OrderSourcesName, "%Zalo%"));
                }

                // Filter theo customerName, customerPhone và mã đơn (orders.order_code)
                // Tìm trong orders.shipping_full_name, orders.shipping_phone_number và order_code
                if (!string.IsNullOrEmpty(customerName) && !string.IsNullOrEmpty(customerPhone) && customerName == customerPhone)
                {
                    var searchTerm = customerName.Trim();
                    query = query.Where(o => 
                        (o.ShippingFullName != null && EF.Functions.Like(o.ShippingFullName, $"%{searchTerm}%")) ||
                        (o.ShippingPhoneNumber != null && EF.Functions.Like(o.ShippingPhoneNumber, $"%{searchTerm}%")) ||
                        (o.OrderCode != null && EF.Functions.Like(o.OrderCode, $"%{searchTerm}%")));
                }
                else
                {
                    // Filter riêng biệt nếu khác nhau
                    if (!string.IsNullOrEmpty(customerName))
                    {
                        query = query.Where(o => o.ShippingFullName != null && EF.Functions.Like(o.ShippingFullName, $"%{customerName}%"));
                    }

                    if (!string.IsNullOrEmpty(customerPhone))
                    {
                        var phoneTerm = customerPhone.Trim();
                        query = query.Where(o => 
                            (o.ShippingPhoneNumber != null && EF.Functions.Like(o.ShippingPhoneNumber, $"%{customerPhone}%")) ||
                            (o.OrderCode != null && EF.Functions.Like(o.OrderCode, $"%{phoneTerm}%")));
                    }
                }

                // Filter theo creatorName
                if (!string.IsNullOrEmpty(creatorName))
                {
                    query = query.Where(o => o.Creator != null && EF.Functions.Like(o.Creator.Name, $"%{creatorName}%"));
                }

                // Filter theo careName
                if (!string.IsNullOrEmpty(careName))
                {
                    query = query.Where(o => o.AssigningCareId != null && _dbContext.PosUsers.Any(u => u.Id == o.AssigningCareId && EF.Functions.Like(u.Name, $"%{careName}%")));
                }

                // Load orders với Include để đảm bảo có đầy đủ navigation properties
                // Mapping: orders.customer_id → customers.id (qua Include)
                ordersWithIncludes = await query
                    .OrderByDescending(o => o.InsertedAt)
                    .Take(limit)
                    .ToListAsync();
                totalCount = ordersWithIncludes.Count;
            }
            
            _logger.LogInformation("🔍 [GetOrderDetails] Đã load {Count} orders với Include", ordersWithIncludes.Count);
            
            // Log sample để debug - kiểm tra xem Include có load được Customer không
            if (ordersWithIncludes.Count > 0)
            {
                var sample = ordersWithIncludes.First();
                _logger.LogInformation("🔍 [GetOrderDetails] Sample order: Id={Id}, orders.customer_id={CustomerId}, customers.id={CustomerIdFromNav}, customers.name={CustomerName}", 
                    sample.Id, 
                    sample.CustomerId ?? "null", 
                    sample.Customer?.Id ?? "null",
                    sample.Customer?.Name ?? "null");
                
                // Kiểm tra xem có bao nhiêu orders có Customer được load
                var ordersWithCustomer = ordersWithIncludes.Count(o => o.Customer != null);
                var ordersWithoutCustomer = ordersWithIncludes.Count(o => o.Customer == null && !string.IsNullOrEmpty(o.CustomerId));
                _logger.LogInformation("🔍 [GetOrderDetails] Orders có Customer: {WithCustomer}, Orders không có Customer (nhưng có customer_id): {WithoutCustomer}", 
                    ordersWithCustomer, ordersWithoutCustomer);
            }
            
            // Lấy tất cả CustomerIds từ orders (orders.customer_id → customers.id)
            var customerIds = ordersWithIncludes
                .Where(o => !string.IsNullOrEmpty(o.CustomerId))
                .Select(o => o.CustomerId!)
                .Distinct()
                .ToList();
            
            _logger.LogInformation("🔍 [GetOrderDetails] Tìm thấy {Count} unique CustomerIds từ orders (orders.customer_id)", customerIds.Count);
            
            // Log sample CustomerIds để debug
            if (customerIds.Count > 0)
            {
                _logger.LogInformation("🔍 [GetOrderDetails] Sample CustomerIds: {SampleIds}", 
                    string.Join(", ", customerIds.Take(5)));
            }
            
            var creatorIds = ordersWithIncludes
                .Where(o => !string.IsNullOrEmpty(o.CreatorId))
                .Select(o => o.CreatorId!)
                .Distinct()
                .ToList();
            
            var careIds = ordersWithIncludes
                .Where(o => !string.IsNullOrEmpty(o.AssigningCareId))
                .Select(o => o.AssigningCareId!)
                .Distinct()
                .ToList();
            
            // Load PosUsers cho creators và care staff
            var posUsers = await _dbContext.PosUsers
                .Where(u => creatorIds.Contains(u.Id) || careIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Name);
            
            // Load lt_real, lt_tay, note cho tất cả customers (theo orders.customer_id)
            var customerExtras = await _dbContext.Customers
                .Where(c => customerIds.Contains(c.Id))
                .ToDictionaryAsync(
                    c => c.Id,
                    c => new { c.LtReal, c.LtTay, c.Note });
            
            _logger.LogInformation("🔍 [GetOrderDetails] Đã load thông tin LT/Note cho {Count} customers", customerExtras.Count);
            
            // Map orders thành DTO với đầy đủ thông tin
            var ordersList = ordersWithIncludes.Select(o => 
            {
                // Lấy tên khách: TRỰC TIẾP từ orders.shipping_full_name
                var customerName = !string.IsNullOrEmpty(o.ShippingFullName) ? o.ShippingFullName : null;
                
                // Lấy SĐT: TRỰC TIẾP từ orders.shipping_phone_number
                var customerPhone = !string.IsNullOrEmpty(o.ShippingPhoneNumber) ? o.ShippingPhoneNumber : null;
                
                // LT_Real / Lt_tay / Note: orders.customer_id → customers
                decimal? ltReal = null;
                decimal? ltTay = null;
                string? customerNote = null;
                if (!string.IsNullOrEmpty(o.CustomerId) && customerExtras.TryGetValue(o.CustomerId, out var cx))
                {
                    ltReal = cx.LtReal;
                    ltTay = cx.LtTay;
                    customerNote = cx.Note;
                }
                
                return new
                {
                    o.Id,
                    OrderCode = o.OrderCode,
                    o.Status,
                    o.StatusName,
                    o.TotalPrice,
                    o.ShippingFee,
                    o.Cod,
                    o.MoneyToCollect,
                    o.InsertedAt,
                    o.UpdatedAt,
                    o.TimeAssignCare,
                    // Thông tin khách hàng - LẤY TRỰC TIẾP TỪ orders.shipping_full_name và orders.shipping_phone_number
                    CustomerName = customerName,
                    CustomerPhone = customerPhone,
                    CustomerId = o.CustomerId,
                    // Thông tin người tạo đơn
                    CreatorName = !string.IsNullOrEmpty(o.CreatorId) && posUsers.TryGetValue(o.CreatorId, out var creatorName) ? creatorName : o.Creator?.Name,
                    CreatorId = o.CreatorId,
                    // Thông tin người chăm sóc
                    CareName = !string.IsNullOrEmpty(o.AssigningCareId) && posUsers.TryGetValue(o.AssigningCareId, out var careName) ? careName : null,
                    CareId = o.AssigningCareId,
                    // LT Real (từ customers.lt_real); LT tay + note (từ customers.lt_tay, customers.note)
                    LtReal = ltReal,
                    LtTay = ltTay,
                    Note = customerNote,
                    // Thông tin khác
                    OrderSourcesName = o.OrderSourcesName,
                    WarehouseId = o.WarehouseId
                };
            }).ToList();
            
            // Filter theo LT Real nếu có
            if (!string.IsNullOrEmpty(filterLtReal))
            {
                if (filterLtReal.Equals(">4", StringComparison.OrdinalIgnoreCase))
                {
                    // Filter LT Real > 4
                    ordersList = ordersList.Where(o => o.LtReal.HasValue && o.LtReal.Value > 4).ToList();
                    _logger.LogInformation("🔍 [GetOrderDetails] Filter theo LT Real > 4: {Count} orders", ordersList.Count);
                }
                else if (decimal.TryParse(filterLtReal, out var ltRealValue))
                {
                    // Filter LT Real = giá trị cụ thể (1, 2, 3, 4, hoặc 0.5, 1.5, etc.)
                    ordersList = ordersList.Where(o => o.LtReal.HasValue && o.LtReal.Value == ltRealValue).ToList();
                    _logger.LogInformation("🔍 [GetOrderDetails] Filter theo LT Real = {LtReal}: {Count} orders", ltRealValue, ordersList.Count);
                }
            }

            // Lấy danh sách sản phẩm cho từng đơn hàng
            // QUAN TRỌNG: Load products TRƯỚC KHI filter excludeCombo để không bị mất dữ liệu
            // Mapping ĐÚNG theo DB:
            //   orders.id → order_items.order_id
            //   order_items.variation_id → product_variations.id
            //   product_variations.name → tên sản phẩm (đã bao gồm cả biến thể)
            // CHỈ CẦN lấy product_variations.name, KHÔNG CẦN JOIN với products
            var orderIdsForProducts = ordersWithIncludes.Select(o => o.Id).ToList();
            
            _logger.LogInformation("🔍 [GetOrderDetails] Đang load order items cho {Count} orders: {SampleIds}", 
                orderIdsForProducts.Count, string.Join(", ", orderIdsForProducts.Take(5)));
            
            // Debug: Kiểm tra tổng số order_items có trong DB cho các orders này
            var totalOrderItemsCount = await _dbContext.OrderItems
                .Where(oi => orderIdsForProducts.Contains(oi.OrderId))
                .CountAsync();
            _logger.LogInformation("🔍 [GetOrderDetails] Tổng số order_items trong DB cho các orders này: {Count}", totalOrderItemsCount);
            
            // Debug: Kiểm tra số order_items có variation_id
            var orderItemsWithVariationIdCount = await _dbContext.OrderItems
                .Where(oi => orderIdsForProducts.Contains(oi.OrderId) && !string.IsNullOrEmpty(oi.VariationId))
                .CountAsync();
            _logger.LogInformation("🔍 [GetOrderDetails] Số order_items có variation_id: {Count}", orderItemsWithVariationIdCount);
            
            // Load tất cả order_items trước
            var allOrderItems = await _dbContext.OrderItems
                .Where(oi => orderIdsForProducts.Contains(oi.OrderId))
                .ToListAsync();
            
            _logger.LogInformation("🔍 [GetOrderDetails] Tổng số order_items: {Count}", allOrderItems.Count);
            _logger.LogInformation("🔍 [GetOrderDetails] Số order_items có variation_id: {Count}", 
                allOrderItems.Count(oi => !string.IsNullOrEmpty(oi.VariationId)));
            _logger.LogInformation("🔍 [GetOrderDetails] Số order_items có product_id: {Count}", 
                allOrderItems.Count(oi => !string.IsNullOrEmpty(oi.ProductId)));
            _logger.LogInformation("🔍 [GetOrderDetails] Số order_items có variation_name: {Count}", 
                allOrderItems.Count(oi => !string.IsNullOrEmpty(oi.VariationName)));
            
            // Debug: Log sample order_items để kiểm tra
            if (allOrderItems.Count > 0)
            {
                var sample = allOrderItems.Take(3).ToList();
                foreach (var item in sample)
                {
                    _logger.LogInformation("🔍 [GetOrderDetails] Sample order_item: OrderId={OrderId}, ProductId={ProductId}, VariationId={VariationId}, VariationName={VariationName}", 
                        item.OrderId, item.ProductId ?? "null", item.VariationId ?? "null", item.VariationName ?? "null");
                }
            }
            
            // Load tất cả product_variations vào memory để join (nếu có variation_id)
            var allProductVariations = await _dbContext.ProductVariations
                .ToListAsync();
            
            _logger.LogInformation("🔍 [GetOrderDetails] Tổng số product_variations: {Count}", allProductVariations.Count);
            
            // Load tất cả products vào memory để join (nếu có product_id)
            var allProducts = await _dbContext.Products
                .ToListAsync();
            
            _logger.LogInformation("🔍 [GetOrderDetails] Tổng số products: {Count}", allProducts.Count);
            
            // Tạo dictionary để lookup nhanh
            var productVariationsDict = allProductVariations
                .ToDictionary(pv => pv.Id, pv => pv, StringComparer.OrdinalIgnoreCase); // Case-insensitive comparison
            
            var productsDict = allProducts
                .ToDictionary(p => p.Id, p => p, StringComparer.OrdinalIgnoreCase); // Case-insensitive comparison
            
            _logger.LogInformation("🔍 [GetOrderDetails] Đã tạo dictionary với {Count} product_variations và {Count} products", 
                productVariationsDict.Count, productsDict.Count);
            
            // Xử lý TẤT CẢ order_items (không filter)
            // Logic ưu tiên:
            // 1. Nếu có variation_id → join với product_variations để lấy tên
            // 2. Nếu không có variation_id nhưng có product_id → join với products để lấy tên
            // 3. Nếu không có cả hai nhưng có variation_name → dùng variation_name
            // 4. Nếu không có cả ba → "Sản phẩm không xác định"
            var orderItemsWithProducts = allOrderItems
                .Select(oi =>
                {
                    string productName = null;
                    string source = "unknown";
                    
                    // Ưu tiên 1: Nếu có variation_id, join với product_variations
                    if (!string.IsNullOrEmpty(oi.VariationId))
                    {
                        var variationId = oi.VariationId.Trim();
                        if (productVariationsDict.TryGetValue(variationId, out var pv))
                        {
                            productName = pv.Name;
                            source = "product_variations";
                        }
                    }
                    
                    // Ưu tiên 2: Nếu không có từ product_variations, thử join với products qua product_id
                    if (string.IsNullOrEmpty(productName) && !string.IsNullOrEmpty(oi.ProductId))
                    {
                        var productId = oi.ProductId.Trim();
                        if (productsDict.TryGetValue(productId, out var product))
                        {
                            productName = product.Name;
                            source = "products";
                        }
                    }
                    
                    // Ưu tiên 3: Nếu không có từ products, dùng variation_name
                    if (string.IsNullOrEmpty(productName) && !string.IsNullOrEmpty(oi.VariationName))
                    {
                        productName = oi.VariationName;
                        source = "variation_name";
                    }
                    
                    // Fallback: Nếu vẫn không có, dùng "Sản phẩm không xác định"
                    if (string.IsNullOrEmpty(productName))
                    {
                        productName = "Sản phẩm không xác định";
                        source = "fallback";
                    }
                    
                    return new
                    {
                        OrderId = oi.OrderId,
                        VariationId = oi.VariationId,
                        ProductId = oi.ProductId,
                        ProductName = productName,
                        Quantity = oi.Quantity,
                        Source = source, // Debug: biết tên sản phẩm lấy từ đâu
                        VariationName = (string?)null // Không cần variation name riêng vì đã có trong ProductName
                    };
                })
                .ToList();
            
            // Debug: Thống kê nguồn tên sản phẩm
            var statsBySource = orderItemsWithProducts
                .GroupBy(x => x.Source)
                .ToDictionary(g => g.Key, g => g.Count());
            _logger.LogInformation("🔍 [GetOrderDetails] Thống kê nguồn tên sản phẩm: {Stats}", 
                string.Join(", ", statsBySource.Select(kvp => $"{kvp.Key}={kvp.Value}")));
            
            _logger.LogInformation("🔍 [GetOrderDetails] Đã load {Count} order items với products", orderItemsWithProducts.Count());
            
            // Debug: Kiểm tra số order_items có product_variations được tìm thấy
            var orderItemsWithProductVariation = orderItemsWithProducts.Count(x => !string.IsNullOrEmpty(x.ProductName) && x.ProductName != "Sản phẩm không xác định");
            var orderItemsWithoutProductVariation = orderItemsWithProducts.Count(x => x.ProductName == "Sản phẩm không xác định");
            _logger.LogInformation("🔍 [GetOrderDetails] Order items có product_variations: {WithPV}, không có: {WithoutPV}", 
                orderItemsWithProductVariation, orderItemsWithoutProductVariation);
            
            // Debug: Log một số sample để kiểm tra
            if (orderItemsWithProducts.Count() > 0)
            {
                var sample = orderItemsWithProducts.Take(3).ToList();
                foreach (var item in sample)
                {
                    _logger.LogInformation("🔍 [GetOrderDetails] Sample: OrderId={OrderId}, VariationId={VariationId}, ProductName={ProductName}, Quantity={Quantity}", 
                        item.OrderId, item.VariationId, item.ProductName, item.Quantity);
                }
            }
            else
            {
                _logger.LogWarning("⚠️ [GetOrderDetails] KHÔNG TÌM THẤY order items nào! Có thể do:");
                _logger.LogWarning("   1. Orders không có order_items");
                _logger.LogWarning("   2. Order_items không có variation_id");
                _logger.LogWarning("   3. Mapping orders.id → order_items.order_id không đúng");
            }

            // Xử lý filter theo LT
            bool shouldExcludeCombo = excludeCombo;
            bool shouldFilterLt12 = false;
            
            if (!string.IsNullOrEmpty(filterLt))
            {
                if (filterLt.Equals("LT_LE", StringComparison.OrdinalIgnoreCase))
                {
                    shouldExcludeCombo = true; // LT Lẻ = đơn không thuộc combo
                    _logger.LogInformation("🔍 [GetOrderDetails] Filter theo LT Lẻ (excludeCombo = true)");
                }
                else if (filterLt.Equals("LT_1_2", StringComparison.OrdinalIgnoreCase))
                {
                    shouldFilterLt12 = true; // LT 1/2 = đơn thuộc combo LT 1/2
                    _logger.LogInformation("🔍 [GetOrderDetails] Filter theo LT 1/2");
                }
            }
            
            // Nếu excludeCombo = true hoặc filterLt = LT_LE, filter chỉ những đơn KHÔNG thuộc combo
            if (shouldExcludeCombo)
            {
                _logger.LogInformation("🔍 [GetOrderDetails] Đang filter chỉ những đơn KHÔNG thuộc combo...");
                
                // Load combos từ database
                var combos = await _dbContext.Combos.ToListAsync();
                var ltCombos = combos
                    .GroupBy(c => c.ComboName)
                    .Select(g => new LtCombo
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new LtComboProduct
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToList();
                
                // Lấy tất cả order items của các orders này để kiểm tra combo
                // Sử dụng orderIdsForProducts để đảm bảo có đầy đủ items
                var allOrderItemsForCombo = await _dbContext.OrderItems
                    .Where(oi => orderIdsForProducts.Contains(oi.OrderId))
                    .ToListAsync();
                
                var orderItemsByOrderId = allOrderItemsForCombo
                    .GroupBy(oi => oi.OrderId)
                    .ToDictionary(g => g.Key, g => g.ToList());
                
                // Lấy lại orders từ database để có đầy đủ thông tin
                // Sử dụng orderIdsForProducts để đảm bảo có đầy đủ orders
                var ordersWithItems = await _dbContext.Orders
                    .Where(o => orderIdsForProducts.Contains(o.Id))
                    .ToListAsync();
                
                // Filter chỉ những đơn KHÔNG thuộc combo
                var ordersNotInCombo = new List<long>();
                foreach (var order in ordersWithItems)
                {
                    if (orderItemsByOrderId.TryGetValue(order.Id, out var orderItems))
                    {
                        if (!CheckOrderMatchesCombo(order, orderItems, ltCombos))
                        {
                            ordersNotInCombo.Add(order.Id);
                        }
                    }
                    else
                    {
                        // Đơn không có items thì không thuộc combo
                        ordersNotInCombo.Add(order.Id);
                    }
                }
                
                _logger.LogInformation("🔍 [GetOrderDetails] Tìm thấy {Count}/{Total} đơn KHÔNG thuộc combo", ordersNotInCombo.Count, ordersList.Count);
                
                // Filter ordersList chỉ giữ lại những đơn không thuộc combo
                // Giữ nguyên tất cả thông tin từ ordersList ban đầu (CustomerName, CustomerPhone, etc.)
                ordersList = ordersList.Where(o => ordersNotInCombo.Contains(o.Id)).ToList();
                
                // Cập nhật lại orderItemsWithProducts để chỉ giữ items của các đơn không thuộc combo
                // QUAN TRỌNG: Filter orderItemsWithProducts sau khi đã load đầy đủ từ database
                orderItemsWithProducts = orderItemsWithProducts
                    .Where(oi => ordersNotInCombo.Contains(oi.OrderId))
                    .ToList();
                
                _logger.LogInformation("🔍 [GetOrderDetails] Sau khi filter excludeCombo: {Count} orders, {ItemCount} order items", 
                    ordersList.Count, orderItemsWithProducts.Count());
            }
            
            // Xử lý filter LT 1/2
            if (shouldFilterLt12)
            {
                _logger.LogInformation("🔍 [GetOrderDetails] Đang filter chỉ những đơn thuộc combo LT 1/2...");
                
                // Load combos LT 1/2 từ database
                var combosLt12 = await _dbContext.Combo1_2s.ToListAsync();
                var lt12Combos = combosLt12
                    .GroupBy(c => c.ComboName)
                    .Select(g => new LtCombo
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new LtComboProduct
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToList();
                
                // Lấy tất cả order items của các orders này để kiểm tra combo
                var allOrderItemsLt12 = await _dbContext.OrderItems
                    .Where(oi => orderIdsForProducts.Contains(oi.OrderId))
                    .ToListAsync();
                
                var orderItemsByOrderIdLt12 = allOrderItemsLt12
                    .GroupBy(oi => oi.OrderId)
                    .ToDictionary(g => g.Key, g => g.ToList());
                
                // Lấy lại orders từ database để có đầy đủ thông tin
                var ordersWithItemsLt12 = await _dbContext.Orders
                    .Where(o => orderIdsForProducts.Contains(o.Id))
                    .ToListAsync();
                
                // Filter chỉ những đơn thuộc combo LT 1/2
                var ordersInLt12Combo = new List<long>();
                foreach (var order in ordersWithItemsLt12)
                {
                    if (orderItemsByOrderIdLt12.TryGetValue(order.Id, out var orderItems))
                    {
                        if (CheckOrderMatchesCombo(order, orderItems, lt12Combos))
                        {
                            ordersInLt12Combo.Add(order.Id);
                        }
                    }
                }
                
                _logger.LogInformation("🔍 [GetOrderDetails] Tìm thấy {Count}/{Total} đơn thuộc combo LT 1/2", ordersInLt12Combo.Count, ordersList.Count);
                
                // Filter ordersList chỉ giữ lại những đơn thuộc combo LT 1/2
                ordersList = ordersList.Where(o => ordersInLt12Combo.Contains(o.Id)).ToList();
                
                // Cập nhật lại orderItemsWithProducts để chỉ giữ items của các đơn thuộc combo LT 1/2
                orderItemsWithProducts = orderItemsWithProducts
                    .Where(oi => ordersInLt12Combo.Contains(oi.OrderId))
                    .ToList();
                
                _logger.LogInformation("🔍 [GetOrderDetails] Sau khi filter LT 1/2: {Count} orders, {ItemCount} order items", 
                    ordersList.Count, orderItemsWithProducts.Count());
            }

            // Lấy loại LT trực tiếp từ orders.lt_type trong DB (đã được tính toán sẵn)
            // Chỉ tính toán lại nếu lt_type là NULL (chưa được tính toán)
            // Tạo dictionary để lưu loại LT cho mỗi đơn từ DB
            var ltTypeByOrderId = new Dictionary<long, string>();
            var ordersNeedCalculation = new List<Order>(); // Danh sách orders cần tính toán lại
            
            foreach (var order in ordersWithIncludes.Where(o => orderIdsForProducts.Contains(o.Id)))
            {
                // Nếu đã có lt_type trong DB, lấy trực tiếp
                if (!string.IsNullOrEmpty(order.LtType))
                {
                    // Map từ DB value sang display value
                    switch (order.LtType.ToUpper())
                    {
                        case "FULL":
                            ltTypeByOrderId[order.Id] = "LT";
                            break;
                        case "HALF":
                            ltTypeByOrderId[order.Id] = "LT 1/2";
                            break;
                        case "ODD":
                            ltTypeByOrderId[order.Id] = "LT Lẻ";
                            break;
                        default:
                            ltTypeByOrderId[order.Id] = "LT Lẻ";
                            break;
                    }
                }
                else
                {
                    // Nếu chưa có lt_type, cần tính toán lại
                    ordersNeedCalculation.Add(order);
                    ltTypeByOrderId[order.Id] = "LT Lẻ"; // Mặc định tạm thời
                }
            }
            
            // Chỉ tính toán lại cho các orders chưa có lt_type
            if (ordersNeedCalculation.Count > 0)
            {
                _logger.LogInformation("🔍 [GetOrderDetails] Có {Count} orders chưa có lt_type, sẽ tính toán lại...", ordersNeedCalculation.Count);
                
                // Load combo LT và LT 1/2 để tính toán
                var allCombosLT = await _dbContext.Combos.ToListAsync();
                var ltCombosForCheck = allCombosLT
                    .GroupBy(c => c.ComboName)
                    .Select(g => new LtCombo
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new LtComboProduct
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToList();
                
                var allCombosLT12 = await _dbContext.Combo1_2s.ToListAsync();
                var lt12CombosForCheck = allCombosLT12
                    .GroupBy(c => c.ComboName)
                    .Select(g => new LtCombo
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new LtComboProduct
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToList();
                
                // Load order items cho các orders cần tính toán
                var orderIdsNeedCalculation = ordersNeedCalculation.Select(o => o.Id).ToList();
                var orderItemsForCalculation = await _dbContext.OrderItems
                    .Where(oi => orderIdsNeedCalculation.Contains(oi.OrderId))
                    .ToListAsync();
                
                var orderItemsByOrderIdForCalc = orderItemsForCalculation
                    .GroupBy(oi => oi.OrderId)
                    .ToDictionary(g => g.Key, g => g.ToList());
                
                // Tính toán lt_type cho từng order
                foreach (var order in ordersNeedCalculation)
                {
                    if (orderItemsByOrderIdForCalc.TryGetValue(order.Id, out var orderItems))
                    {
                        string ltTypeValue;
                        // Logic: Kiểm tra combo LT trước → combo LT 1/2 → ODD
                        if (CheckOrderMatchesCombo(order, orderItems, ltCombosForCheck))
                        {
                            ltTypeValue = "FULL";
                            ltTypeByOrderId[order.Id] = "LT";
                        }
                        else if (CheckOrderMatchesCombo(order, orderItems, lt12CombosForCheck))
                        {
                            ltTypeValue = "HALF";
                            ltTypeByOrderId[order.Id] = "LT 1/2";
                        }
                        else
                        {
                            ltTypeValue = "ODD";
                            ltTypeByOrderId[order.Id] = "LT Lẻ";
                        }
                        
                        // Cập nhật vào database
                        order.LtType = ltTypeValue;
                        _dbContext.Orders.Update(order);
                    }
                    else
                    {
                        // Không có order items → LT Lẻ
                        order.LtType = "ODD";
                        ltTypeByOrderId[order.Id] = "LT Lẻ";
                        _dbContext.Orders.Update(order);
                    }
                }
                
                // Lưu thay đổi vào database
                try
                {
                    await _dbContext.SaveChangesAsync();
                    _logger.LogInformation("✅ [GetOrderDetails] Đã tính toán và cập nhật lt_type cho {Count} orders", ordersNeedCalculation.Count);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ [GetOrderDetails] Không thể cập nhật lt_type: {Message}", ex.Message);
                }
            }

            // Group sản phẩm theo OrderId và tạo string danh sách
            // ProductName đã bao gồm cả biến thể từ product_variations.name, không cần VariationName riêng
            // Mỗi sản phẩm xuống dòng riêng để dễ đọc
            var productsByOrderId = orderItemsWithProducts
                .GroupBy(x => x.OrderId)
                .ToDictionary(
                    g => g.Key,
                    g => string.Join("\n", g.Select(x => 
                    {
                        // Chỉ hiển thị ProductName (đã có từ product_variations.name)
                        return $"{x.ProductName}{(x.Quantity > 1 ? $" x{x.Quantity}" : "")}";
                    }))
                );
            
            _logger.LogInformation("🔍 [GetOrderDetails] Đã group products cho {Count} orders", productsByOrderId.Count());
            
            // Debug: Log một số sample productsByOrderId
            if (productsByOrderId.Count() > 0)
            {
                var sampleProducts = productsByOrderId.Take(3).ToList();
                foreach (var kvp in sampleProducts)
                {
                    _logger.LogInformation("🔍 [GetOrderDetails] Sample products: OrderId={OrderId}, Products={Products}", 
                        kvp.Key, kvp.Value);
                }
            }

            // Map products vào orders
            var orders = ordersList.Select(o => new
            {
                o.Id,
                o.OrderCode,
                o.Status,
                o.StatusName,
                o.TotalPrice,
                o.ShippingFee,
                o.Cod,
                o.MoneyToCollect,
                o.InsertedAt,
                o.UpdatedAt,
                o.TimeAssignCare,
                o.CustomerName,
                o.CustomerPhone,
                o.CustomerId,
                o.CreatorName,
                o.CreatorId,
                o.CareName,
                o.CareId,
                o.LtReal,
                o.LtTay,
                o.Note,
                o.OrderSourcesName,
                o.WarehouseId,
                Products = productsByOrderId.ContainsKey(o.Id) ? productsByOrderId[o.Id] : null,
                LtType = ltTypeByOrderId.TryGetValue(o.Id, out var ltType) ? ltType : "LT Lẻ",
                Tick = ordersWithIncludes.FirstOrDefault(ord => ord.Id == o.Id)?.Tick ?? false
            }).ToList();

            // Lưu thay đổi lt_type vào database
            try
            {
                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("✅ [GetOrderDetails] Đã cập nhật lt_type cho các đơn hàng");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [GetOrderDetails] Không thể cập nhật lt_type: {Message}", ex.Message);
            }

            _logger.LogInformation("✅ [GetOrderDetails] Đã load {Count} đơn hàng", orders.Count);
            
            // Log một số đơn hàng để debug
            if (orders.Count > 0)
            {
                var sampleOrder = orders.First();
                _logger.LogInformation("🔍 [GetOrderDetails] Sample order: Id={Id}, CustomerName={CustomerName}, CustomerPhone={CustomerPhone}, Products={Products}", 
                    sampleOrder.Id, sampleOrder.CustomerName ?? "null", sampleOrder.CustomerPhone ?? "null", sampleOrder.Products ?? "null");
            }

            return Ok(new
            {
                orders,
                totalCount,
                page,
                pageSize
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi lấy danh sách đơn hàng: {Message}", ex.Message);
            return StatusCode(500, new { error = ex.Message, stackTrace = ex.StackTrace, innerException = ex.InnerException?.Message });
        }
    }

    /// <summary>
    /// Cập nhật LT người nhập (lt_tay) và ghi chú (note) trên bảng customers — dùng cho màn Check LT Real.
    /// </summary>
    [HttpPut("customer/{customerId}/check-lt-real")]
    public async Task<IActionResult> UpdateCustomerCheckLtReal(
        [FromRoute] string customerId,
        [FromBody] UpdateCustomerCheckLtRealRequest? body)
    {
        if (string.IsNullOrWhiteSpace(customerId))
            return BadRequest(new { success = false, message = "customerId không hợp lệ" });
        if (body == null)
            return BadRequest(new { success = false, message = "Body không hợp lệ" });

        try
        {
            var customer = await _dbContext.Customers.FindAsync(customerId);
            if (customer == null)
                return NotFound(new { success = false, message = "Không tìm thấy khách hàng" });

            customer.LtTay = body.LtTay;
            customer.Note = body.Note;
            customer.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();
            await LogAuditAsync("CAP_NHAT_LT_TAY_NOTE", $"Customer {customerId}: lt_tay={body.LtTay}, note length={body.Note?.Length ?? 0}");

            return Ok(new
            {
                success = true,
                customerId,
                ltTay = customer.LtTay,
                note = customer.Note
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi cập nhật lt_tay/note: {Message}", ex.Message);
            return StatusCode(500, new { success = false, error = ex.Message });
        }
    }

    public class UpdateCustomerCheckLtRealRequest
    {
        [System.Text.Json.Serialization.JsonPropertyName("ltTay")]
        public decimal? LtTay { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("note")]
        public string? Note { get; set; }
    }

    private static string? GetClientIpAddress(HttpContext context)
    {
        // Lấy IP từ header X-Forwarded-For (khi có proxy/load balancer)
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            return forwardedFor.Split(',')[0].Trim();
        }

        // Lấy IP từ header X-Real-IP (khi có nginx proxy)
        var realIp = context.Request.Headers["X-Real-IP"].FirstOrDefault();
        if (!string.IsNullOrEmpty(realIp))
        {
            return realIp;
        }

        // Lấy IP trực tiếp từ connection
        return context.Connection.RemoteIpAddress?.ToString();
    }

    /// <summary>
    /// Endpoint để thêm cột combo_type vào bảng combo (migration)
    /// </summary>
    [HttpPost("add-combo-type-column")]
    public async Task<IActionResult> AddComboTypeColumn()
    {
        try
        {
            _logger.LogInformation("🔄 Bắt đầu thêm cột combo_type vào bảng combo...");
            
            var sqlScript = @"
-- Kiểm tra và thêm cột nếu chưa tồn tại
SET @dbname = DATABASE();
SET @tablename = 'combo';
SET @columnname = 'combo_type';
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
    WHERE
      (TABLE_SCHEMA = @dbname)
      AND (TABLE_NAME = @tablename)
      AND (COLUMN_NAME = @columnname)
  ) > 0,
  'SELECT 1',
  CONCAT('ALTER TABLE ', @tablename, ' ADD COLUMN ', @columnname, ' VARCHAR(10) NULL DEFAULT ''LT'' COMMENT ''Loại combo: LT hoặc LT_1_2''')
));
PREPARE alterIfNotExists FROM @preparedStatement;
EXECUTE alterIfNotExists;
DEALLOCATE PREPARE alterIfNotExists;

-- Cập nhật các combo hiện tại thành 'LT' (mặc định)
UPDATE combo SET combo_type = 'LT' WHERE combo_type IS NULL;

-- Tạo index nếu chưa tồn tại
SET @indexname = 'idx_combo_combo_type';
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.STATISTICS
    WHERE
      (TABLE_SCHEMA = @dbname)
      AND (TABLE_NAME = @tablename)
      AND (INDEX_NAME = @indexname)
  ) > 0,
  'SELECT 1',
  CONCAT('CREATE INDEX ', @indexname, ' ON ', @tablename, '(', @columnname, ')')
));
PREPARE createIndexIfNotExists FROM @preparedStatement;
EXECUTE createIndexIfNotExists;
DEALLOCATE PREPARE createIndexIfNotExists;
";
            
            await _dbContext.Database.ExecuteSqlRawAsync(sqlScript);
            _logger.LogInformation("✅ Đã thêm cột combo_type vào bảng combo");
            
            return Ok(new { Success = true, Message = "Đã thêm cột combo_type vào bảng combo thành công" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi thêm cột combo_type: {Message}", ex.Message);
            return StatusCode(500, new { Success = false, Error = ex.Message });
        }
    }

    /// <summary>
    /// Helper method để kiểm tra order có thỏa mãn combo không (có hỗ trợ thuốc thay thế)
    /// </summary>
    private bool CheckOrderMatchesCombo(Order order, List<OrderItem> orderItems, List<LtCombo>? ltCombos)
    {
        if (ltCombos == null || ltCombos.Count == 0) return false;
        if (orderItems == null || orderItems.Count == 0) return false;
        
        // Load substitution groups một lần (cache trong memory để tránh query nhiều lần)
        // Group theo group_id
        var substitutions = _dbContext.ProductSubstitutions.ToList();
        var substitutionGroups = substitutions
            .GroupBy(s => s.GroupId)
            .ToList();
        
        return CheckOrderMatchesComboWithSubstitutionGroups(order, orderItems, ltCombos, substitutionGroups);
    }
    
    /// <summary>
    /// Helper method để kiểm tra order có thỏa mãn combo không (với substitution groups)
    /// Logic mới: Một nhóm thuốc có thể thay thế cho nhau
    /// Ví dụ: Nhóm [A, B, C, D] - nếu combo cần A x1, nhưng order có B x1 → vẫn match
    /// </summary>
    private bool CheckOrderMatchesComboWithSubstitutionGroups(
        Order order, 
        List<OrderItem> orderItems, 
        List<LtCombo>? ltCombos,
        List<IGrouping<long, ProductSubstitution>> substitutionGroups)
    {
        if (ltCombos == null || ltCombos.Count == 0) return false;
        if (orderItems == null || orderItems.Count == 0) return false;
        
        // Đếm số lượng theo product_id và variation_id trong order
        var productQuantities = orderItems
            .Where(oi => !string.IsNullOrEmpty(oi.ProductId))
            .GroupBy(oi => new { 
                ProductId = oi.ProductId!, 
                VariationId = oi.VariationId ?? string.Empty 
            })
            .ToDictionary(g => g.Key, g => g.Sum(oi => oi.Quantity));
        
        // Kiểm tra từng combo
        foreach (var combo in ltCombos)
        {
            if (combo.Products == null || combo.Products.Count == 0) continue;
            
            bool satisfiesCombo = true;
            foreach (var comboProduct in combo.Products)
            {
                if (string.IsNullOrEmpty(comboProduct.ProductId)) continue;
                
                int requiredQuantity = comboProduct.MinQuantity;
                int availableQuantity = 0;
                
                // 1. Kiểm tra số lượng trực tiếp từ order
                if (!string.IsNullOrEmpty(comboProduct.VariationId))
                {
                    // Có variationId: kiểm tra theo cả productId và variationId
                    var key = new { ProductId = comboProduct.ProductId, VariationId = comboProduct.VariationId };
                    if (productQuantities.TryGetValue(key, out var directQuantity))
                    {
                        availableQuantity += directQuantity;
                    }
                }
                else
                {
                    // Không có variationId: tổng tất cả variations của product này
                    availableQuantity += productQuantities
                        .Where(kv => kv.Key.ProductId == comboProduct.ProductId)
                        .Sum(kv => kv.Value);
                }
                
                // 2. Nếu chưa đủ, kiểm tra nhóm thuốc thay thế
                if (availableQuantity < requiredQuantity)
                {
                    // Tìm nhóm substitution có chứa combo product
                    foreach (var group in substitutionGroups)
                    {
                        var items = group.ToList();
                        if (items == null || items.Count == 0) continue;
                        
                        // Kiểm tra xem combo product có trong nhóm này không
                        var comboProductInGroup = items.FirstOrDefault(item =>
                            item.ProductId == comboProduct.ProductId
                            && (string.IsNullOrEmpty(comboProduct.VariationId)
                                ? string.IsNullOrEmpty(item.VariationId)
                                : item.VariationId == comboProduct.VariationId));
                        
                        if (comboProductInGroup == null) continue;
                        
                        int comboProductQuantity = comboProductInGroup.Quantity;
                        
                        // Nếu combo product có trong nhóm, kiểm tra xem order có thuốc nào trong nhóm không
                        int neededQuantity = requiredQuantity - availableQuantity;
                        
                        // Tính số lượng cần từ combo product (theo quantity của nó trong nhóm)
                        // Ví dụ: combo cần A x1, comboProductInGroup.quantity = 1
                        // Nếu thiếu 1 A, cần 1 đơn vị từ bất kỳ thuốc nào trong nhóm
                        int neededUnits = (int)Math.Ceiling((double)neededQuantity / comboProductQuantity);
                        
                        // Kiểm tra xem order có thuốc nào trong nhóm với số lượng đủ không
                        foreach (var groupItem in items)
                        {
                            // Bỏ qua chính combo product (đã check ở trên)
                            if (groupItem.ProductId == comboProduct.ProductId
                                && (string.IsNullOrEmpty(comboProduct.VariationId)
                                    ? string.IsNullOrEmpty(groupItem.VariationId)
                                    : groupItem.VariationId == comboProduct.VariationId))
                            {
                                continue;
                            }
                            
                            // Tính số lượng cần từ groupItem (theo quantity của nó trong nhóm)
                            // Ví dụ: cần 1 unit, groupItem.quantity = 2 → cần 2 groupItem
                            int neededFromGroupItem = neededUnits * groupItem.Quantity;
                            
                            // Kiểm tra số lượng groupItem trong order
                            int orderItemQuantity = 0;
                            if (!string.IsNullOrEmpty(groupItem.VariationId))
                            {
                                var groupItemKey = new { ProductId = groupItem.ProductId, VariationId = groupItem.VariationId };
                                if (productQuantities.TryGetValue(groupItemKey, out var qty))
                                {
                                    orderItemQuantity = qty;
                                }
                            }
                            else
                            {
                                orderItemQuantity = productQuantities
                                    .Where(kv => kv.Key.ProductId == groupItem.ProductId)
                                    .Sum(kv => kv.Value);
                            }
                            
                            // Nếu có đủ groupItem, tính vào availableQuantity
                            if (orderItemQuantity >= neededFromGroupItem)
                            {
                                // Tính số lượng combo product tương đương từ groupItem
                                // Ví dụ: groupItem có 2, quantity=2 → tương đương 2 units → tương đương 2 comboProduct (nếu comboProduct.quantity=1)
                                int equivalentQuantity = (orderItemQuantity / groupItem.Quantity) * comboProductQuantity;
                                availableQuantity += equivalentQuantity;
                                break; // Chỉ cần một thuốc trong nhóm match là đủ
                            }
                        }
                        
                        if (availableQuantity >= requiredQuantity)
                        {
                            break; // Đã đủ, không cần check nhóm khác
                        }
                    }
                }
                
                // 3. Kiểm tra lại sau khi đã tính substitutions
                if (availableQuantity < requiredQuantity)
                {
                    satisfiesCombo = false;
                    break;
                }
            }
            
            if (satisfiesCombo)
            {
                return true;
            }
        }
        
        return false;
    }

    // ==================== SUBSTITUTION GROUPS API ====================
    
    /// <summary>
    /// Lấy danh sách tất cả substitution groups
    /// </summary>
    [HttpGet("substitution-groups")]
    public async Task<IActionResult> GetSubstitutionGroups()
    {
        try
        {
            _logger.LogInformation("🔍 [GetSubstitutionGroups] Bắt đầu lấy danh sách substitution groups...");
            
            try
            {
                var substitutions = await _dbContext.ProductSubstitutions
                    .OrderBy(s => s.GroupName)
                    .ThenBy(s => s.ProductId)
                    .ToListAsync();
                
                _logger.LogInformation("✅ [GetSubstitutionGroups] Đã load {Count} substitutions từ database", substitutions.Count);
                
                // Group theo group_id và group_name
                var groups = substitutions
                    .GroupBy(s => new { s.GroupId, s.GroupName })
                    .Select(g => new
                    {
                        GroupId = g.Key.GroupId,
                        GroupName = g.Key.GroupName,
                        Items = g.Select(s => new
                        {
                            Id = s.Id,
                            ProductId = s.ProductId,
                            VariationId = s.VariationId,
                            Quantity = s.Quantity
                        }).ToList()
                    })
                    .ToList();
                
                _logger.LogInformation("✅ [GetSubstitutionGroups] Đã group thành {Count} groups", groups.Count);
                
                return Ok(new
                {
                    Success = true,
                    Data = groups.Select(g => new
                    {
                        GroupId = g.GroupId,
                        GroupName = g.GroupName,
                        Items = g.Items.Select(item => new
                        {
                            Id = item.Id,
                            ProductId = item.ProductId,
                            VariationId = item.VariationId,
                            Quantity = item.Quantity
                        }).ToList()
                    })
                });
            }
            catch (Exception dbEx)
            {
                _logger.LogError(dbEx, "❌ [GetSubstitutionGroups] Lỗi khi query database: {Message}", dbEx.Message);
                if (dbEx.InnerException != null)
                {
                    _logger.LogError(dbEx.InnerException, "❌ [GetSubstitutionGroups] InnerException: {Message}", dbEx.InnerException.Message);
                }
                
                // Nếu bảng chưa tồn tại hoặc chưa migrate, trả về danh sách rỗng
                if (dbEx.Message.Contains("doesn't exist") || dbEx.Message.Contains("Unknown column") || dbEx.Message.Contains("Table"))
                {
                    _logger.LogWarning("⚠️ [GetSubstitutionGroups] Bảng product_substitutions chưa được migrate, trả về danh sách rỗng");
                    return Ok(new
                    {
                        Success = true,
                        Data = new List<object>()
                    });
                }
                
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi lấy substitution groups: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi lấy substitution groups: {ex.Message}",
                StackTrace = ex.StackTrace,
                InnerException = ex.InnerException?.Message
            });
        }
    }
    
    /// <summary>
    /// Tạo mới substitution group
    /// </summary>
    [HttpPost("substitution-groups")]
    public async Task<IActionResult> CreateSubstitutionGroup([FromBody] CreateSubstitutionGroupRequest request)
    {
        try
        {
            if (request == null || string.IsNullOrEmpty(request.GroupName) || request.Items == null || request.Items.Count == 0)
            {
                return BadRequest(new { Success = false, Message = "Thông tin không hợp lệ" });
            }
            
            // Tạo group_id mới (dùng timestamp hoặc random)
            long groupId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            
            // Thêm các items vào group
            foreach (var item in request.Items)
            {
                if (string.IsNullOrEmpty(item.ProductId)) continue;
                
                var substitution = new ProductSubstitution
                {
                    GroupId = groupId,
                    GroupName = request.GroupName,
                    ProductId = item.ProductId,
                    VariationId = item.VariationId,
                    Quantity = item.Quantity > 0 ? item.Quantity : 1,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                
                _dbContext.ProductSubstitutions.Add(substitution);
            }
            
            await _dbContext.SaveChangesAsync();
            
            // Log audit
            await LogAuditAsync("TAO_NHOM_THUOC_THAY_THE", $"Tạo nhóm thuốc thay thế: {request.GroupName} với {request.Items.Count} thuốc");
            
            return Ok(new
            {
                Success = true,
                Message = "Tạo nhóm thuốc thay thế thành công",
                Data = new
                {
                    GroupId = groupId,
                    GroupName = request.GroupName
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi tạo substitution group: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi tạo substitution group: {ex.Message}"
            });
        }
    }
    
    /// <summary>
    /// Cập nhật substitution group
    /// </summary>
    [HttpPut("substitution-groups/{groupId}")]
    public async Task<IActionResult> UpdateSubstitutionGroup(long groupId, [FromBody] CreateSubstitutionGroupRequest request)
    {
        try
        {
            if (request == null || string.IsNullOrEmpty(request.GroupName) || request.Items == null || request.Items.Count == 0)
            {
                return BadRequest(new { Success = false, Message = "Thông tin không hợp lệ" });
            }
            
            // Tìm tất cả substitutions của group này
            var existingSubstitutions = await _dbContext.ProductSubstitutions
                .Where(s => s.GroupId == groupId)
                .ToListAsync();
            
            if (existingSubstitutions.Count == 0)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhóm thuốc thay thế" });
            }
            
            // Xóa tất cả items cũ
            _dbContext.ProductSubstitutions.RemoveRange(existingSubstitutions);
            
            // Thêm items mới với group_name mới
            foreach (var item in request.Items)
            {
                if (string.IsNullOrEmpty(item.ProductId)) continue;
                
                var substitution = new ProductSubstitution
                {
                    GroupId = groupId,
                    GroupName = request.GroupName,
                    ProductId = item.ProductId,
                    VariationId = item.VariationId,
                    Quantity = item.Quantity > 0 ? item.Quantity : 1,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                
                _dbContext.ProductSubstitutions.Add(substitution);
            }
            
            await _dbContext.SaveChangesAsync();
            
            // Log audit
            await LogAuditAsync("SUA_NHOM_THUOC_THAY_THE", $"Sửa nhóm thuốc thay thế GroupId {groupId}: {request.GroupName}");
            
            return Ok(new
            {
                Success = true,
                Message = "Cập nhật nhóm thuốc thay thế thành công"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi cập nhật substitution group: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi cập nhật substitution group: {ex.Message}"
            });
        }
    }
    
    /// <summary>
    /// Xóa substitution group
    /// </summary>
    [HttpDelete("substitution-groups/{groupId}")]
    public async Task<IActionResult> DeleteSubstitutionGroup(long groupId)
    {
        try
        {
            // Tìm tất cả substitutions của group này
            var substitutions = await _dbContext.ProductSubstitutions
                .Where(s => s.GroupId == groupId)
                .ToListAsync();
            
            if (substitutions.Count == 0)
            {
                return NotFound(new { Success = false, Message = "Không tìm thấy nhóm thuốc thay thế" });
            }
            
            var groupName = substitutions.First().GroupName;
            
            // Xóa tất cả substitutions của group
            _dbContext.ProductSubstitutions.RemoveRange(substitutions);
            await _dbContext.SaveChangesAsync();
            
            // Log audit
            await LogAuditAsync("XOA_NHOM_THUOC_THAY_THE", $"Xóa nhóm thuốc thay thế GroupId {groupId}: {groupName}");
            
            return Ok(new
            {
                Success = true,
                Message = "Xóa nhóm thuốc thay thế thành công"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi xóa substitution group: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi xóa substitution group: {ex.Message}"
            });
        }
    }

    // Request DTOs
    public class CreateSubstitutionGroupRequest
    {
        public string GroupName { get; set; } = string.Empty;
        public List<SubstitutionGroupItemRequest> Items { get; set; } = new();
    }
    
    public class SubstitutionGroupItemRequest
    {
        public string ProductId { get; set; } = string.Empty;
        public string? VariationId { get; set; }
        public int Quantity { get; set; } = 1;
    }

    /// <summary>
    /// Helper method để log audit vào database
    /// </summary>
    private async Task LogAuditAsync(string action, string details)
    {
        try
        {
            var clientIp = Request.Headers["X-Forwarded-For"].FirstOrDefault() 
                ?? Request.Headers["X-Real-IP"].FirstOrDefault()
                ?? HttpContext.Connection.RemoteIpAddress?.ToString() 
                ?? "Unknown";
            
            var auditLog = new AuditLog
            {
                Action = action,
                Resource = "API",
                RequestPath = Request.Path,
                RequestMethod = Request.Method,
                IpAddress = clientIp,
                UserAgent = Request.Headers["User-Agent"].ToString(),
                Status = "SUCCESS",
                StatusCode = 200,
                Details = details,
                CreatedAt = DateTime.UtcNow
            };
            
            _dbContext.AuditLogs.Add(auditLog);
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ Không thể lưu audit log: {Message}", ex.Message);
            // Không throw exception để không ảnh hưởng đến request chính
        }
    }

    /// <summary>
    /// Tính và cập nhật LT_Real cho một customer dựa trên <c>orders.lt_type</c> (đã gán sẵn, ví dụ sau <c>calculate-lt-type-for-all-orders</c>).
    /// Chỉ đếm đơn <c>status = 3</c> (đã nhận): FULL → +1, HALF → +0.5, ODD / NULL / khác → +0.
    /// </summary>
    private async Task<decimal> CalculateAndUpdateLtReal(string customerId)
    {
        if (string.IsNullOrEmpty(customerId)) return 0;

        var receivedOrders = await _dbContext.Orders
            .Where(o => o.CustomerId == customerId && o.Status == 3)
            .OrderBy(o => o.InsertedAt)
            .ToListAsync();

        decimal ltReal = 0;
        foreach (var order in receivedOrders)
        {
            var t = order.LtType?.Trim();
            if (string.Equals(t, "FULL", StringComparison.OrdinalIgnoreCase))
                ltReal += 1m;
            else if (string.Equals(t, "HALF", StringComparison.OrdinalIgnoreCase))
                ltReal += 0.5m;
            // ODD, null, rỗng: không cộng
        }

        _logger.LogInformation("📊 Customer {CustomerId}: lt_real = {LtReal} (từ {Count} đơn status=3, theo lt_type)",
            customerId, ltReal, receivedOrders.Count);

        var customer = await _dbContext.Customers.FindAsync(customerId);
        if (customer != null)
        {
            customer.LtReal = ltReal;
            await _dbContext.SaveChangesAsync();
        }

        return ltReal;
    }

    /// <summary>
    /// Endpoint để thêm cột LT_Real vào bảng customers (migration)
    /// </summary>
    [HttpPost("add-lt-real-column")]
    public async Task<IActionResult> AddLtRealColumn()
    {
        try
        {
            _logger.LogInformation("🔄 Bắt đầu thêm cột LT_Real vào bảng customers...");
            
            var sqlScript = @"
-- Kiểm tra và thêm cột nếu chưa tồn tại
SET @dbname = DATABASE();
SET @tablename = 'customers';
SET @columnname = 'lt_real';
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
    WHERE
      (TABLE_SCHEMA = @dbname)
      AND (TABLE_NAME = @tablename)
      AND (COLUMN_NAME = @columnname)
  ) > 0,
  'SELECT 1',
  CONCAT('ALTER TABLE ', @tablename, ' ADD COLUMN ', @columnname, ' DECIMAL(10,2) NULL DEFAULT NULL COMMENT ''Số lần mua thực tế thuộc combo (LT thực tế) - có thể là 0.5 cho combo 1/2''')
));
PREPARE alterIfNotExists FROM @preparedStatement;
EXECUTE alterIfNotExists;
DEALLOCATE PREPARE alterIfNotExists;

-- Tạo index nếu chưa tồn tại
SET @indexname = 'idx_customers_lt_real';
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.STATISTICS
    WHERE
      (TABLE_SCHEMA = @dbname)
      AND (TABLE_NAME = @tablename)
      AND (INDEX_NAME = @indexname)
  ) > 0,
  'SELECT 1',
  CONCAT('CREATE INDEX ', @indexname, ' ON ', @tablename, '(lt_real)')
));
PREPARE createIndexIfNotExists FROM @preparedStatement;
EXECUTE createIndexIfNotExists;
DEALLOCATE PREPARE createIndexIfNotExists;
";
            
            await _dbContext.Database.ExecuteSqlRawAsync(sqlScript);
            _logger.LogInformation("✅ Cột LT_Real đã được thêm vào bảng customers!");
            
            return Ok(new
            {
                Success = true,
                Message = "Cột LT_Real đã được thêm vào bảng customers thành công!"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi thêm cột LT_Real: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi thêm cột LT_Real: {ex.Message}",
                Error = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Endpoint để tính và cập nhật LT_Real cho tất cả customers
    /// </summary>
    [HttpPost("calculate-lt-real")]
    public async Task<IActionResult> CalculateLtRealForAllCustomers()
    {
        try
        {
            _logger.LogInformation("🔄 Bắt đầu tính LT_Real hàng loạt (set-based) theo orders.status=3 và orders.lt_type...");

            var totalCount = await _dbContext.Customers
                .CountAsync(c => _dbContext.Orders.Any(o => o.CustomerId == c.Id));

            var customersWithReceivedOrders = await _dbContext.Customers
                .CountAsync(c => _dbContext.Orders.Any(o => o.CustomerId == c.Id && o.Status == 3));

            _logger.LogInformation("👥 Customers có orders: {TotalCount}", totalCount);
            _logger.LogInformation("📊 Customers có orders status=3: {ReceivedCount}", customersWithReceivedOrders);

            // Tính LT_Real trực tiếp từ orders.status=3:
            // FULL = +1, HALF = +0.5, ODD/NULL/khác = +0
            var bulkUpdateSql = @"
UPDATE customers c
LEFT JOIN (
    SELECT
        o.customer_id AS customer_id,
        SUM(
            CASE
                WHEN UPPER(TRIM(IFNULL(o.lt_type, ''))) = 'FULL' THEN 1
                WHEN UPPER(TRIM(IFNULL(o.lt_type, ''))) = 'HALF' THEN 0.5
                ELSE 0
            END
        ) AS lt_real_value
    FROM orders o
    WHERE o.status = 3
      AND o.customer_id IS NOT NULL
      AND TRIM(o.customer_id) <> ''
    GROUP BY o.customer_id
) x ON x.customer_id = c.id
SET
    c.lt_real = IFNULL(x.lt_real_value, 0),
    c.updated_at = UTC_TIMESTAMP()
WHERE EXISTS (
    SELECT 1
    FROM orders o2
    WHERE o2.customer_id = c.id
);";

            var affectedRows = await _dbContext.Database.ExecuteSqlRawAsync(bulkUpdateSql);

            var customersWithLtReal = await _dbContext.Customers
                .CountAsync(c =>
                    _dbContext.Orders.Any(o => o.CustomerId == c.Id) &&
                    c.LtReal.HasValue &&
                    c.LtReal.Value > 0);
            var customersWithoutLtReal = totalCount - customersWithLtReal;

            _logger.LogInformation("✅ Hoàn thành cập nhật LT_Real hàng loạt. AffectedRows={AffectedRows}", affectedRows);
            _logger.LogInformation("📊 Tổng kết: {Total} customers, {WithLtReal} có LT_Real > 0, {WithoutLtReal} có LT_Real = 0",
                totalCount, customersWithLtReal, customersWithoutLtReal);

            return Ok(new
            {
                Success = true,
                Message = $"Đã cập nhật LT_Real hàng loạt cho {totalCount} customers có orders",
                UpdatedCount = totalCount,
                TotalCount = totalCount,
                AffectedRows = affectedRows,
                CustomersWithStatus3Orders = customersWithReceivedOrders,
                CustomersWithLtReal = customersWithLtReal,
                CustomersWithoutLtReal = customersWithoutLtReal
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi tính LT_Real cho tất cả customers: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Error = ex.Message,
                StackTrace = ex.StackTrace
            });
        }
    }

    /// <summary>
    /// Endpoint để tính và cập nhật lt_type cho tất cả orders
    /// </summary>
    [HttpPost("calculate-lt-type-for-all-orders")]
    public async Task<IActionResult> CalculateLtTypeForAllOrders()
    {
        try
        {
            _logger.LogInformation("🔄 Bắt đầu tính lt_type cho tất cả orders...");

            // Load tất cả combos LT và LT 1/2
            var allCombosLT = await _dbContext.Combos.ToListAsync();
            var ltCombos = allCombosLT
                .GroupBy(c => c.ComboName)
                .Select(g => new LtCombo
                {
                    Id = g.First().Id,
                    Name = g.Key ?? "Combo",
                    Products = g.Select(c => new LtComboProduct
                    {
                        ProductId = c.ProductId ?? string.Empty,
                        VariationId = c.VariationId ?? string.Empty,
                        MinQuantity = c.Quantity
                    }).ToList()
                })
                .ToList();

            var allCombosLT12 = await _dbContext.Combo1_2s.ToListAsync();
            var lt12Combos = allCombosLT12
                .GroupBy(c => c.ComboName)
                .Select(g => new LtCombo
                {
                    Id = g.First().Id,
                    Name = g.Key ?? "Combo",
                    Products = g.Select(c => new LtComboProduct
                    {
                        ProductId = c.ProductId ?? string.Empty,
                        VariationId = c.VariationId ?? string.Empty,
                        MinQuantity = c.Quantity
                    }).ToList()
                })
                .ToList();

            // Load tất cả orders có status = 3 (Đã nhận)
            var allOrders = await _dbContext.Orders
                .Where(o => o.Status == 3)
                .ToListAsync();

            _logger.LogInformation("📦 Tìm thấy {Count} orders có status = 3", allOrders.Count);

            // Load tất cả order items
            var allOrderIds = allOrders.Select(o => o.Id).ToList();
            var allOrderItems = await _dbContext.OrderItems
                .Where(oi => allOrderIds.Contains(oi.OrderId))
                .ToListAsync();

            var orderItemsByOrderId = allOrderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            int updatedCount = 0;
            int fullCount = 0;
            int halfCount = 0;
            int oddCount = 0;

            // Tính toán và cập nhật lt_type cho từng order
            foreach (var order in allOrders)
            {
                string? newLtType = null;

                if (orderItemsByOrderId.TryGetValue(order.Id, out var orderItems))
                {
                    // Logic: Kiểm tra combo LT trước → combo LT 1/2 → ODD
                    // 1. Kiểm tra xem đơn có thuộc combo LT không (ưu tiên cao nhất)
                    if (CheckOrderMatchesCombo(order, orderItems, ltCombos))
                    {
                        newLtType = "FULL";
                        fullCount++;
                    }
                    // 2. Nếu không thuộc combo LT, kiểm tra xem có thuộc combo LT 1/2 không
                    else if (CheckOrderMatchesCombo(order, orderItems, lt12Combos))
                    {
                        newLtType = "HALF";
                        halfCount++;
                    }
                    // 3. Nếu không thuộc combo nào → LT Lẻ
                    else
                    {
                        newLtType = "ODD";
                        oddCount++;
                    }
                }
                else
                {
                    newLtType = "ODD";
                    oddCount++;
                }

                // Chỉ cập nhật nếu khác với giá trị hiện tại
                if (order.LtType != newLtType)
                {
                    order.LtType = newLtType;
                    updatedCount++;
                }
            }

            // Lưu tất cả thay đổi
            await _dbContext.SaveChangesAsync();

            _logger.LogInformation("✅ Đã tính và cập nhật lt_type cho {UpdatedCount}/{Total} orders", updatedCount, allOrders.Count);
            _logger.LogInformation("📊 Thống kê: FULL={FullCount}, HALF={HalfCount}, ODD={OddCount}", fullCount, halfCount, oddCount);

            return Ok(new
            {
                Success = true,
                Message = $"Đã tính và cập nhật lt_type cho {updatedCount}/{allOrders.Count} orders",
                UpdatedCount = updatedCount,
                TotalCount = allOrders.Count,
                Statistics = new
                {
                    Full = fullCount,
                    Half = halfCount,
                    Odd = oddCount
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi tính lt_type cho tất cả orders: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Message = $"Lỗi khi tính lt_type: {ex.Message}",
                Error = ex.ToString()
            });
        }
    }

    /// <summary>
    /// Cập nhật trạng thái tick cho một đơn hàng
    /// </summary>
    [HttpPut("order/{orderId}/tick")]
    public async Task<IActionResult> UpdateOrderTick([FromRoute] long orderId, [FromBody] UpdateTickRequest request)
    {
        try
        {
            var order = await _dbContext.Orders.FindAsync(orderId);
            if (order == null)
            {
                return NotFound(new { Error = "Không tìm thấy đơn hàng", OrderId = orderId });
            }

            order.Tick = request.Tick;
            await _dbContext.SaveChangesAsync();

            _logger.LogInformation("✅ [UpdateOrderTick] Đã cập nhật tick cho order {OrderId}: {Tick}", orderId, request.Tick);

            return Ok(new
            {
                Success = true,
                OrderId = orderId,
                Tick = order.Tick ?? false
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [UpdateOrderTick] Lỗi khi cập nhật tick cho order {OrderId}: {Message}", orderId, ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    public class UpdateTickRequest
    {
        public bool Tick { get; set; }
    }

    /// <summary>
    /// Gộp các đơn hàng vào một mức Liệu trình (LT)
    /// </summary>
    [HttpPost("merge-orders-to-lt")]
    public async Task<IActionResult> MergeOrdersToLt([FromBody] MergeOrdersToLtRequest request)
    {
        try
        {
            if (request.OrderIds == null || request.OrderIds.Count == 0)
            {
                return BadRequest(new { Error = "Danh sách đơn hàng không được rỗng" });
            }

            if (request.LtLevel < 1 || request.LtLevel > 4)
            {
                return BadRequest(new { Error = "Mức LT phải từ 1 đến 4" });
            }

            _logger.LogInformation("🔄 [MergeOrdersToLt] Bắt đầu gộp {Count} đơn hàng vào LT {LtLevel}", 
                request.OrderIds.Count, request.LtLevel);

            // Lấy các đơn hàng từ database
            var orders = await _dbContext.Orders
                .Where(o => request.OrderIds.Contains(o.Id))
                .ToListAsync();

            if (orders.Count != request.OrderIds.Count)
            {
                var foundIds = orders.Select(o => o.Id).ToList();
                var missingIds = request.OrderIds.Except(foundIds).ToList();
                _logger.LogWarning("⚠️ [MergeOrdersToLt] Không tìm thấy {Count} đơn hàng: {Ids}", 
                    missingIds.Count, string.Join(", ", missingIds));
            }

            if (orders.Count == 0)
            {
                return NotFound(new { Error = "Không tìm thấy đơn hàng nào" });
            }

            // Lấy danh sách customer IDs (loại bỏ null và duplicate)
            // Nếu đơn hàng không có CustomerId, thử lấy từ ShippingPhoneNumber để tìm customer
            var customerIds = new List<string>();
            
            foreach (var order in orders)
            {
                if (!string.IsNullOrEmpty(order.CustomerId))
                {
                    customerIds.Add(order.CustomerId);
                }
                else if (!string.IsNullOrEmpty(order.ShippingPhoneNumber))
                {
                    // Tìm customer theo số điện thoại
                    var customer = await _dbContext.Customers
                        .FirstOrDefaultAsync(c => !string.IsNullOrEmpty(c.Id) && 
                            _dbContext.CustomerPhoneNumbers
                                .Any(cpn => cpn.CustomerId == c.Id && 
                                    cpn.PhoneNumber == order.ShippingPhoneNumber));
                    
                    if (customer != null && !string.IsNullOrEmpty(customer.Id))
                    {
                        customerIds.Add(customer.Id);
                    }
                }
            }
            
            customerIds = customerIds.Distinct().ToList();

            if (customerIds.Count == 0)
            {
                _logger.LogWarning("⚠️ [MergeOrdersToLt] Không tìm thấy customer cho {Count} đơn hàng. OrderIds: {Ids}", 
                    orders.Count, string.Join(", ", orders.Select(o => o.Id)));
                
                // Vẫn tiếp tục xử lý nhưng chỉ log warning, không return error
                // Vì có thể đơn hàng này không cần tính LT_Real
                _logger.LogInformation("ℹ️ [MergeOrdersToLt] Tiếp tục xử lý mà không tính LT_Real vì không có customer");
            }

            // Tính lại LT_Real cho từng customer (theo orders.lt_type)
            int updatedCustomers = 0;
            if (customerIds.Count > 0)
            {
                foreach (var customerId in customerIds)
                {
                    try
                    {
                        var newLtReal = await CalculateAndUpdateLtReal(customerId);
                        updatedCustomers++;
                        _logger.LogInformation("✅ [MergeOrdersToLt] Đã cập nhật LT_Real cho customer {CustomerId}: {LtReal}", 
                            customerId, newLtReal);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "❌ [MergeOrdersToLt] Lỗi khi tính LT_Real cho customer {CustomerId}: {Message}", 
                            customerId, ex.Message);
                    }
                }
            }
            else
            {
                _logger.LogInformation("ℹ️ [MergeOrdersToLt] Không có customer nào để cập nhật LT_Real");
            }

            _logger.LogInformation("✅ [MergeOrdersToLt] Hoàn thành: Đã xử lý {OrderCount} đơn hàng, cập nhật {CustomerCount} khách hàng", 
                orders.Count, updatedCustomers);

            return Ok(new
            {
                Success = true,
                Message = $"Đã gộp {orders.Count} đơn hàng vào LT {request.LtLevel} thành công",
                OrderCount = orders.Count,
                CustomerCount = updatedCustomers,
                LtLevel = request.LtLevel
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [MergeOrdersToLt] Lỗi khi gộp đơn hàng vào LT: {Message}", ex.Message);
            return StatusCode(500, new
            {
                Success = false,
                Error = ex.Message
            });
        }
    }

    public class MergeOrdersToLtRequest
    {
        public List<long> OrderIds { get; set; } = new List<long>();
        public int LtLevel { get; set; }
    }

    /// <summary>
    /// Endpoint test để kiểm tra backend có hoạt động không
    /// </summary>
    [HttpGet("test")]
    public IActionResult Test()
    {
        return Ok(new { Message = "Backend đang hoạt động!", Timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Endpoint để insert test data cho khách hàng A
    /// </summary>
    [HttpPost("insert-test-data")]
    public async Task<IActionResult> InsertTestData()
    {
        try
        {
            _logger.LogInformation("🔄 Bắt đầu insert test data...");
            
            // Bước 1: Tìm hoặc tạo user "son"
            var userSon = await _dbContext.PosUsers.FirstOrDefaultAsync(u => u.Name == "son");
            if (userSon == null)
            {
                userSon = new PosUser
                {
                    Id = $"user-son-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                    Name = "son",
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.PosUsers.Add(userSon);
                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("✅ Đã tạo user 'son' với ID: {UserId}", userSon.Id);
            }
            else
            {
                _logger.LogInformation("✅ Tìm thấy user 'son' với ID: {UserId}", userSon.Id);
            }
            
            // Bước 2: Tìm hoặc tạo customer với tên "A" và SĐT "0888241102"
            var customer = await _dbContext.Customers
                .Join(_dbContext.CustomerPhoneNumbers, c => c.Id, cpn => cpn.CustomerId, (c, cpn) => new { Customer = c, PhoneNumber = cpn.PhoneNumber })
                .Where(x => x.PhoneNumber == "0888241102")
                .Select(x => x.Customer)
                .FirstOrDefaultAsync();
            
            if (customer == null)
            {
                customer = new Customer
                {
                    Id = $"customer-test-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                    ShopId = 1,
                    Name = "A",
                    InsertedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.Customers.Add(customer);
                await _dbContext.SaveChangesAsync();
                
                // Tạo phone number
                var phoneNumber = new CustomerPhoneNumber
                {
                    CustomerId = customer.Id,
                    PhoneNumber = "0888241102",
                    IsPrimary = true,
                    CreatedAt = DateTime.UtcNow
                };
                _dbContext.CustomerPhoneNumbers.Add(phoneNumber);
                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("✅ Đã tạo customer 'A' với ID: {CustomerId}", customer.Id);
            }
            else
            {
                _logger.LogInformation("✅ Tìm thấy customer 'A' với ID: {CustomerId}", customer.Id);
            }
            
            // Bước 3: Tìm hoặc tạo các sản phẩm
            var products = new Dictionary<string, (Product Product, ProductVariation Variation)>();
            
            var productNames = new[]
            {
                ("TESTOFE PRO", "TESTOFE PRO", 100000m),
                ("BETA ZINC MAX", "BETA ZINC MAX", 150000m),
                ("Duraject 60", "Duraject 60", 200000m),
                ("FLUOTIN 20 (H/100v)-VN", "FLUOTIN 20 (H/100v)-VN", 180000m),
                ("Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim", "Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim", 250000m)
            };
            
            foreach (var (productName, variationName, price) in productNames)
            {
                var product = await _dbContext.Products.FirstOrDefaultAsync(p => p.Name.Contains(productName));
                if (product == null)
                {
                    product = new Product
                    {
                        Id = $"product-{productName.ToLower().Replace(" ", "-")}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                        ShopId = 1,
                        Name = productName,
                        IsComposite = 0,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.Products.Add(product);
                    await _dbContext.SaveChangesAsync();
                }
                
                var variation = await _dbContext.ProductVariations.FirstOrDefaultAsync(v => v.ProductId == product.Id);
                if (variation == null)
                {
                    variation = new ProductVariation
                    {
                        Id = $"variation-{productName.ToLower().Replace(" ", "-")}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                        ProductId = product.Id,
                        ShopId = 1,
                        Name = variationName,
                        RetailPrice = price,
                        IsComposite = 0,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.ProductVariations.Add(variation);
                    await _dbContext.SaveChangesAsync();
                }
                
                products[productName] = (product, variation);
                _logger.LogInformation("✅ Đã tìm/tạo sản phẩm: {ProductName}", productName);
            }
            
            // Bước 4: Tạo 6 đơn hàng
            var orders = new[]
            {
                new { Date = new DateTime(2024, 1, 2, 10, 0, 0), Items = new[] { ("TESTOFE PRO", 2), ("BETA ZINC MAX", 1), ("Duraject 60", 2) }, OrderId = 99990001L },
                new { Date = new DateTime(2024, 2, 2, 10, 0, 0), Items = new[] { ("TESTOFE PRO", 1), ("BETA ZINC MAX", 1), ("FLUOTIN 20 (H/100v)-VN", 3), ("Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim", 2) }, OrderId = 99990002L },
                new { Date = new DateTime(2024, 3, 2, 10, 0, 0), Items = new[] { ("TESTOFE PRO", 1) }, OrderId = 99990003L },
                new { Date = new DateTime(2024, 4, 2, 10, 0, 0), Items = new[] { ("TESTOFE PRO", 1), ("BETA ZINC MAX", 1), ("FLUOTIN 20 (H/100v)-VN", 3), ("Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim", 2) }, OrderId = 99990004L },
                new { Date = new DateTime(2024, 5, 2, 10, 0, 0), Items = new[] { ("TESTOFE PRO", 2), ("BETA ZINC MAX", 1), ("Duraject 60", 2) }, OrderId = 99990005L },
                new { Date = new DateTime(2024, 6, 2, 10, 0, 0), Items = new[] { ("TESTOFE PRO", 1) }, OrderId = 99990006L }
            };
            
            int orderCount = 0;
            foreach (var orderData in orders)
            {
                // Kiểm tra xem order đã tồn tại chưa
                var existingOrder = await _dbContext.Orders.FindAsync(orderData.OrderId);
                if (existingOrder != null)
                {
                    _logger.LogInformation("⚠️ Order {OrderId} đã tồn tại, bỏ qua", orderData.OrderId);
                    continue;
                }
                
                // Tính tổng tiền
                decimal totalPrice = 0;
                foreach (var (itemName, qty) in orderData.Items)
                {
                    if (products.TryGetValue(itemName, out var prod))
                    {
                        totalPrice += prod.Variation.RetailPrice * qty;
                    }
                }
                
                var order = new Order
                {
                    Id = orderData.OrderId,
                    OrderCode = orderData.OrderId.ToString(),
                    ShopId = 1,
                    CustomerId = customer.Id,
                    CreatorId = userSon.Id,
                    Status = 3,
                    StatusName = "Đã nhận",
                    TotalPrice = totalPrice,
                    ShippingFee = 0,
                    Cod = totalPrice,
                    MoneyToCollect = totalPrice,
                    TotalDiscount = 0,
                    ShippingFullName = "A",
                    ShippingPhoneNumber = "0888241102",
                    InsertedAt = orderData.Date,
                    UpdatedAt = orderData.Date,
                    Tick = false,
                    LtType = null
                };
                
                _dbContext.Orders.Add(order);
                await _dbContext.SaveChangesAsync();
                
                // Tạo order items
                foreach (var (itemName, qty) in orderData.Items)
                {
                    if (products.TryGetValue(itemName, out var prod))
                    {
                        var orderItem = new OrderItem
                        {
                            OrderId = order.Id,
                            ProductId = prod.Product.Id,
                            VariationId = prod.Variation.Id,
                            VariationName = prod.Variation.Name,
                            Quantity = qty,
                            RetailPrice = prod.Variation.RetailPrice,
                            TotalDiscount = 0
                        };
                        _dbContext.OrderItems.Add(orderItem);
                    }
                }
                
                await _dbContext.SaveChangesAsync();
                orderCount++;
                _logger.LogInformation("✅ Đã tạo order {OrderId} với {ItemCount} items", orderData.OrderId, orderData.Items.Length);
            }
            
            _logger.LogInformation("✅ Đã hoàn thành insert test data: {OrderCount} orders", orderCount);
            
            return Ok(new 
            { 
                Success = true,
                Message = $"Đã thêm {orderCount} đơn hàng test thành công!",
                OrderCount = orderCount,
                CustomerId = customer.Id,
                UserId = userSon.Id
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi insert test data: {Message}", ex.Message);
            return StatusCode(500, new { Error = ex.Message, StackTrace = ex.StackTrace });
        }
    }

    /// <summary>
    /// Phiên bản tối ưu của GetPerformanceReport sử dụng raw SQL query để tính toán nhanh hơn
    /// </summary>
    private async Task<IActionResult> GetPerformanceReportOptimized(
        DateTime? fromDate,
        DateTime? toDate,
        bool zaloOnly = true,
        bool useInsertedAtForDataReceived = false,
        bool excludeSaleStaff = true,
        string? fromDayVn = null,
        string? toDayVn = null)
    {
        try
        {
            DateTime dataReceivedMonthStart;
            DateTime dataReceivedMonthEnd;

            if (TryParseVnWallCalendarRangeToUtc(fromDayVn, toDayVn, out var vnStartUtc, out var vnEndExUtc))
            {
                dataReceivedMonthStart = vnStartUtc;
                dataReceivedMonthEnd = vnEndExUtc;
            }
            else
            {
                // Mặc định: 5 tháng gần nhất
                if (!fromDate.HasValue)
                    fromDate = DateTime.SpecifyKind(DateTime.UtcNow.AddMonths(-5).Date, DateTimeKind.Utc);
                if (!toDate.HasValue)
                    toDate = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc);

                // Convert timezone: ngày lịch (Unspecified/local legacy) → UTC như DB
                var utcOffset = TimeSpan.FromHours(-7);
                dataReceivedMonthStart = DateTime.SpecifyKind(fromDate.Value.Date.Add(utcOffset), DateTimeKind.Utc);
                dataReceivedMonthEnd = DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).Add(utcOffset), DateTimeKind.Utc);
            }

            _logger.LogInformation(
                "🚀 [OPTIMIZED] Query: {From} .. {To} | zaloOnly={Zalo} insertedAt={Ins} excludeSaleStaff={ExSale}",
                dataReceivedMonthStart, dataReceivedMonthEnd, zaloOnly, useInsertedAtForDataReceived, excludeSaleStaff);

            var userWhereClause = excludeSaleStaff
                ? "name IS NOT NULL AND TRIM(name) <> '' AND LOWER(name) NOT LIKE '%sale%' AND LOWER(name) NOT LIKE '%ads%'"
                : "name IS NOT NULL AND TRIM(name) <> ''";

            var zaloClause = zaloOnly ? "AND o.order_sources_name LIKE '%Zalo%'" : string.Empty;

            var confirmedOrdersCte = useInsertedAtForDataReceived
                ? $@"
confirmed_orders AS (
    SELECT DISTINCT
        o.id AS order_id,
        o.creator_id,
        o.customer_id,
        o.status,
        (IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)) AS revenue_amount,
        o.lt_type,
        o.tick,
        o.order_sources_name,
        o.inserted_at,
        o.inserted_at AS confirmed_at
    FROM orders o
    WHERE o.inserted_at >= @start
      AND o.inserted_at < @end
      AND o.status NOT IN (6, 7)
      AND o.creator_id IN (SELECT id FROM filtered_users)
      {zaloClause}
),"
                : $@"
confirmed_orders AS (
    SELECT
        o.id AS order_id,
        o.creator_id,
        o.customer_id,
        o.status,
        (IFNULL(o.cod, 0) + IFNULL(o.prepaid, 0)) AS revenue_amount,
        o.lt_type,
        o.tick,
        o.order_sources_name,
        o.inserted_at,
        osh.updated_at AS confirmed_at
    FROM orders o
    INNER JOIN order_status_histories osh
        ON osh.order_id = o.id
       AND osh.id = (
            SELECT osh2.id
            FROM order_status_histories osh2
            WHERE osh2.order_id = o.id
              AND osh2.new_status = 1
              AND osh2.updated_at >= @start
              AND osh2.updated_at < @end
            ORDER BY osh2.updated_at DESC, osh2.id DESC
            LIMIT 1
       )
    WHERE o.creator_id IN (SELECT id FROM filtered_users)
      AND o.status NOT IN (6, 7)
      {zaloClause}
),";

            var sql = $@"
WITH filtered_users AS (
    SELECT id, name
    FROM pos_users
    WHERE {userWhereClause}
),
{confirmedOrdersCte}
user_metrics AS (
    SELECT 
        fu.id AS user_id,
        fu.name AS full_name,
        COUNT(DISTINCT co.order_id) AS total_data_received,
        COUNT(DISTINCT CASE WHEN co.status = 3 THEN co.order_id END) AS total_orders_received,
        COUNT(DISTINCT CASE WHEN co.status = 3 AND co.customer_id IS NOT NULL AND TRIM(co.customer_id) <> '' THEN co.customer_id END) AS distinct_customers,
        COUNT(DISTINCT CASE WHEN co.status = 5 THEN co.order_id END) AS completed_orders,
        COUNT(DISTINCT CASE WHEN co.status IN (6, 7) THEN co.order_id END) AS cancelled_orders,
        COALESCE(SUM(CASE WHEN co.status = 3 THEN IFNULL(co.revenue_amount, 0) ELSE 0 END), 0) AS revenue,
        COUNT(DISTINCT CASE WHEN co.status = 3 AND co.lt_type = 'ODD' THEN co.order_id END) AS lt_le,
        COUNT(DISTINCT CASE WHEN co.status = 3 AND co.lt_type = 'HALF' THEN co.order_id END) AS lt_12,
        COALESCE(SUM(CASE WHEN co.status = 3 AND co.lt_type = 'ODD' THEN IFNULL(co.revenue_amount, 0) ELSE 0 END), 0) AS dt_lt_le,
        COALESCE(SUM(CASE WHEN co.status = 3 AND co.lt_type = 'HALF' THEN IFNULL(co.revenue_amount, 0) ELSE 0 END), 0) AS dt_lt_12
    FROM filtered_users fu
    LEFT JOIN confirmed_orders co ON fu.id = co.creator_id
    GROUP BY fu.id, fu.name
)
SELECT 
    user_id,
    full_name,
    total_data_received,
    total_orders_received,
    distinct_customers,
    completed_orders,
    cancelled_orders,
    revenue,
    lt_le,
    lt_12,
    dt_lt_le,
    dt_lt_12,
    CASE 
        WHEN total_data_received > 0 
        THEN ROUND((completed_orders * 100.0 / total_data_received), 2)
        ELSE 0 
    END AS completion_rate
FROM user_metrics
WHERE total_data_received > 0
ORDER BY full_name";

            // ADO.NET + @start/@end: SqlQueryRaw của EF với Pomelo/MySQL + CTE dễ lỗi map kiểu / không hỗ trợ đầy đủ
            var results = new List<OptimizedPerformanceResult>();
            await _dbContext.Database.OpenConnectionAsync();
            try
            {
                await using var command = _dbContext.Database.GetDbConnection().CreateCommand();
                command.CommandText = sql;
                var pStart = command.CreateParameter();
                pStart.ParameterName = "@start";
                pStart.DbType = DbType.DateTime;
                pStart.Value = dataReceivedMonthStart;
                command.Parameters.Add(pStart);
                var pEnd = command.CreateParameter();
                pEnd.ParameterName = "@end";
                pEnd.DbType = DbType.DateTime;
                pEnd.Value = dataReceivedMonthEnd;
                command.Parameters.Add(pEnd);

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    results.Add(new OptimizedPerformanceResult
                    {
                        UserId = Convert.ToString(reader.GetValue(0)) ?? string.Empty,
                        FullName = reader.IsDBNull(1) ? null : Convert.ToString(reader.GetValue(1)),
                        TotalDataReceived = Convert.ToInt32(reader.GetValue(2)),
                        TotalOrdersReceived = Convert.ToInt32(reader.GetValue(3)),
                        DistinctCustomers = Convert.ToInt32(reader.GetValue(4)),
                        CompletedOrders = Convert.ToInt32(reader.GetValue(5)),
                        CancelledOrders = Convert.ToInt32(reader.GetValue(6)),
                        Revenue = Convert.ToDecimal(reader.GetValue(7)),
                        LtLe = Convert.ToInt32(reader.GetValue(8)),
                        Lt12 = Convert.ToInt32(reader.GetValue(9)),
                        DtLtLe = Convert.ToDecimal(reader.GetValue(10)),
                        DtLt12 = Convert.ToDecimal(reader.GetValue(11)),
                        CompletionRate = Convert.ToDecimal(reader.GetValue(12))
                    });
                }
            }
            finally
            {
                await _dbContext.Database.CloseConnectionAsync();
            }

            _logger.LogInformation("✅ [OPTIMIZED] Đã query được {Count} users", results.Count);

            // Load combos để tính LT1-LT4 (vẫn cần logic C# cho phần này)
            List<LtCombo>? ltCombos = null;
            try
            {
                var combosFromDb = await _dbContext.Combos
                    .Where(c => c.ComboType == null || c.ComboType == "LT")
                    .GroupBy(c => c.ComboName)
                    .Select(g => new LtCombo
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new LtComboProduct
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToListAsync();
                ltCombos = combosFromDb;
            }
            catch (Exception dbEx)
            {
                _logger.LogError(dbEx, "❌ Không thể load combos từ database: {Error}", dbEx.Message);
            }

            // Tính LT/DT cho từng user theo rule customers.lt_real
            var report = new List<PerformanceReportItem>();
            int stt = 1;

            foreach (var result in results)
            {
                    List<LtOrderBucketPoint> status3OrdersForBuckets;
                    if (useInsertedAtForDataReceived)
                    {
                        var status3OrdersQuery = _dbContext.Orders
                            .AsNoTracking()
                            .Where(o =>
                                o.CreatorId == result.UserId &&
                                o.CustomerId != null &&
                                o.Status == 3 &&
                                o.InsertedAt >= dataReceivedMonthStart &&
                                o.InsertedAt < dataReceivedMonthEnd);

                        if (zaloOnly)
                        {
                            status3OrdersQuery = status3OrdersQuery.Where(o => o.OrderSourcesName != null && EF.Functions.Like(o.OrderSourcesName, "%Zalo%"));
                        }

                        status3OrdersForBuckets = await status3OrdersQuery
                            .Select(o => new LtOrderBucketPoint
                            {
                                OrderId = o.Id,
                                CustomerId = o.CustomerId!,
                                LtType = o.LtType,
                                RevenueAmount = o.Cod + (o.Prepaid ?? 0m)
                            })
                            .ToListAsync();
                    }
                    else
                    {
                        var status3OrdersQuery = _dbContext.Orders
                            .AsNoTracking()
                            .Where(o =>
                                o.CreatorId == result.UserId &&
                                o.CustomerId != null &&
                                o.Status == 3);

                        if (zaloOnly)
                        {
                            status3OrdersQuery = status3OrdersQuery.Where(o => o.OrderSourcesName != null && EF.Functions.Like(o.OrderSourcesName, "%Zalo%"));
                        }

                        status3OrdersForBuckets = await (
                            from o in status3OrdersQuery
                            join h in _dbContext.OrderStatusHistories on o.Id equals h.OrderId
                            where h.NewStatus == 1
                               && h.UpdatedAt >= dataReceivedMonthStart
                               && h.UpdatedAt < dataReceivedMonthEnd
                            select new LtOrderBucketPoint
                            {
                                OrderId = o.Id,
                                CustomerId = o.CustomerId!,
                                LtType = o.LtType,
                                RevenueAmount = o.Cod + (o.Prepaid ?? 0m)
                            })
                            .ToListAsync();
                    }

                    // Nhánh history có thể có nhiều dòng trạng thái cho cùng 1 đơn -> khử trùng theo order_id.
                    status3OrdersForBuckets = status3OrdersForBuckets
                        .GroupBy(x => x.OrderId)
                        .Select(g => g.First())
                        .ToList();

                    var ltRuleBuckets = await CalculateLtBucketsByLtRealRuleAsync(status3OrdersForBuckets);

                    var revenueSum = result.Revenue;

                Guid userId;
                if (!Guid.TryParse(result.UserId, out userId))
                {
                    using (var md5 = System.Security.Cryptography.MD5.Create())
                    {
                        var hash = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(result.UserId));
                        userId = new Guid(hash);
                    }
                }

                report.Add(new PerformanceReportItem
                {
                    Stt = stt++,
                    UserId = userId,
                    FullName = result.FullName ?? string.Empty,
                    TotalDataReceived = result.TotalDataReceived,
                    TotalOrdersReceived = result.TotalOrdersReceived,
                    DistinctCustomers = result.DistinctCustomers,
                    CompletedOrders = result.CompletedOrders,
                    CancelledOrders = result.CancelledOrders,
                    CompletionRate = result.CompletionRate,
                    LtLe = ltRuleBuckets.LtLe,
                    Lt12 = ltRuleBuckets.Lt12,
                    Lt1 = ltRuleBuckets.Lt1,
                    Lt2 = ltRuleBuckets.Lt2,
                    Lt3 = ltRuleBuckets.Lt3,
                    Lt4 = ltRuleBuckets.Lt4,
                    DtLtLe = ltRuleBuckets.DtLtLe,
                    DtLt12 = ltRuleBuckets.DtLt12,
                    DtLt1 = ltRuleBuckets.DtLt1,
                    DtLt2 = ltRuleBuckets.DtLt2,
                    DtLt3 = ltRuleBuckets.DtLt3,
                    DtLt4 = ltRuleBuckets.DtLt4,
                    Revenue = revenueSum,
                    Lt = 0 // Tính sau nếu cần
                });
            }

            _logger.LogInformation("✅ [OPTIMIZED] Hoàn thành báo cáo: {Count} users", report.Count);

            return Ok(new
            {
                FromDate = fromDate ?? dataReceivedMonthStart,
                ToDate = toDate ?? dataReceivedMonthEnd,
                Data = report
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [OPTIMIZED] Lỗi khi lấy báo cáo: {Message}", ex.Message);
            return StatusCode(500, new { 
                Error = "Lỗi khi lấy báo cáo hiệu suất (optimized)", 
                Message = ex.Message,
                Detail = ex.GetBaseException().Message,
                InnerException = ex.InnerException?.Message
            });
        }
    }

    private sealed class LtOrderBucketPoint
    {
        public long OrderId { get; set; }
        public string CustomerId { get; set; } = string.Empty;
        public string? LtType { get; set; }
        public decimal RevenueAmount { get; set; }
    }

    private async Task<LtBucketResult> CalculateLtBucketsByLtRealRuleAsync(List<LtOrderBucketPoint> orders)
    {
        var normalizedOrders = orders
            .Where(x => !string.IsNullOrWhiteSpace(x.CustomerId))
            .ToList();

        if (normalizedOrders.Count == 0)
            return new LtBucketResult();

        var customerIds = normalizedOrders
            .Select(x => x.CustomerId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var customerLtMap = await _dbContext.Customers
            .AsNoTracking()
            .Where(c => customerIds.Contains(c.Id))
            .Select(c => new { c.Id, c.LtReal })
            .ToDictionaryAsync(x => x.Id, x => x.LtReal);

        var r = new LtBucketResult();
        foreach (var o in normalizedOrders)
        {
            customerLtMap.TryGetValue(o.CustomerId, out var lt);
            var ltType = (o.LtType ?? string.Empty).Trim().ToUpperInvariant();

            // Rule nghiệp vụ mới:
            // 1) ODD luôn vào LT Lẻ (không phụ thuộc lt_real)
            // 2) HALF:
            //    - nếu lt_real có phần .5 (hoặc null/0) => vào LT 1/2
            //    - nếu lt_real là số nguyên > 0 => vào LT1..LT4 theo lt_real
            // 3) FULL (hoặc loại khác) => vào LT1..LT4 theo lt_real khi lt_real > 0
            if (ltType == "ODD")
            {
                r.LtLe++;
                r.DtLtLe += o.RevenueAmount;
                continue;
            }

            if (ltType == "HALF")
            {
                if (!lt.HasValue || lt.Value == 0m || decimal.Remainder(lt.Value, 1m) != 0m)
                {
                    r.Lt12++;
                    r.DtLt12 += o.RevenueAmount;
                    continue;
                }

                // lt_real là số nguyên: HALF lần này đã đủ ngưỡng lên liệu trình nguyên.
                if (lt.Value == 1m) { r.Lt1++; r.DtLt1 += o.RevenueAmount; }
                else if (lt.Value == 2m) { r.Lt2++; r.DtLt2 += o.RevenueAmount; }
                else if (lt.Value == 3m) { r.Lt3++; r.DtLt3 += o.RevenueAmount; }
                else if (lt.Value >= 4m) { r.Lt4++; r.DtLt4 += o.RevenueAmount; }
                continue;
            }

            if (!lt.HasValue || lt.Value <= 0m)
                continue;

            if (lt.Value == 1m) { r.Lt1++; r.DtLt1 += o.RevenueAmount; }
            else if (lt.Value == 2m) { r.Lt2++; r.DtLt2 += o.RevenueAmount; }
            else if (lt.Value == 3m) { r.Lt3++; r.DtLt3 += o.RevenueAmount; }
            else if (lt.Value >= 4m) { r.Lt4++; r.DtLt4 += o.RevenueAmount; }
        }

        return r;
    }

    /// <summary>
    /// Điểm dữ liệu tối thiểu để gán bucket LT theo timeline đơn FULL của 1 nhân viên.
    /// </summary>
    private sealed class LtBucketOrderPoint
    {
        public long OrderId { get; set; }
        public string CustomerId { get; set; } = string.Empty;
        public DateTime InsertedAt { get; set; }
        public decimal RevenueAmount { get; set; }
    }

    private sealed class LtBucketResult
    {
        public int LtLe, Lt12;
        public int Lt1, Lt2, Lt3, Lt4;
        public decimal DtLtLe, DtLt12;
        public decimal DtLt1, DtLt2, DtLt3, DtLt4;
    }

    /// <summary>
    /// Tính LT1..LT4 theo thời gian lọc:
    /// - Duyệt lịch sử đơn FULL theo customer đến hết kỳ (periodEnd, loại trừ).
    /// - Chỉ đơn nằm trong kỳ [periodStart, periodEnd) mới được cộng vào báo cáo.
    /// - Bucket độc lập: LT1=đơn FULL thứ 1, LT2=thứ 2, LT3=thứ 3, LT4=từ thứ 4 trở đi.
    /// </summary>
    private static LtBucketResult CalculateLtBucketsFromTimeline(
        List<LtBucketOrderPoint> orders,
        DateTime periodStart,
        DateTime periodEnd)
    {
        var sequenceByCustomer = new Dictionary<string, int>(StringComparer.Ordinal);
        var r = new LtBucketResult();

        foreach (var order in orders
                     .OrderBy(o => o.CustomerId, StringComparer.Ordinal)
                     .ThenBy(o => o.InsertedAt)
                     .ThenBy(o => o.OrderId))
        {
            if (!sequenceByCustomer.TryGetValue(order.CustomerId, out var current))
                current = 0;
            current++;
            sequenceByCustomer[order.CustomerId] = current;

            if (order.InsertedAt < periodStart || order.InsertedAt >= periodEnd)
                continue;

            var amt = order.RevenueAmount;
            if (current >= 4) { r.Lt4++; r.DtLt4 += amt; }
            else if (current == 3) { r.Lt3++; r.DtLt3 += amt; }
            else if (current == 2) { r.Lt2++; r.DtLt2 += amt; }
            else { r.Lt1++; r.DtLt1 += amt; }
        }

        return r;
    }

    /// <summary>
    /// DTO cho kết quả query tối ưu (đọc từ reader theo thứ tự cột SELECT)
    /// </summary>
    private class OptimizedPerformanceResult
    {
        public string UserId { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public int TotalDataReceived { get; set; }
        public int TotalOrdersReceived { get; set; }
        public int DistinctCustomers { get; set; }
        public int CompletedOrders { get; set; }
        public int CancelledOrders { get; set; }
        public decimal Revenue { get; set; }
        public int LtLe { get; set; }
        public int Lt12 { get; set; }
        public decimal DtLtLe { get; set; }
        public decimal DtLt12 { get; set; }
        public decimal CompletionRate { get; set; }
    }
}

// Request model cho SaveCombos
public class SaveCombosRequest
{
    [System.Text.Json.Serialization.JsonPropertyName("combos")]
    public List<LtCombo>? Combos { get; set; }
    
    [System.Text.Json.Serialization.JsonPropertyName("comboType")]
    public string? ComboType { get; set; } = "LT"; // 'LT' hoặc 'LT_1_2'
}
