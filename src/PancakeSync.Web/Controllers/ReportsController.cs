using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities;
using PancakeSync.Infrastructure.Data;
using System.Linq;

namespace PancakeSync.Web.Controllers;

[ApiController]
[Route("api/reports-pg")] // Route khác để tránh conflict với ReportsControllerMariaDB
[ApiExplorerSettings(IgnoreApi = true)] // Exclude khỏi Swagger khi dùng MariaDB
public class ReportsController : ControllerBase
{
    private readonly SyncDbContext _dbContext;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(SyncDbContext dbContext, ILogger<ReportsController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Lấy báo cáo hiệu suất nhân viên
    /// CHỈ tính orders Zalo, người tạo = người phân công
    /// </summary>
    [HttpGet("performance")]
    public async Task<IActionResult> GetPerformanceReport(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        try
        {
            // Mặc định: 5 tháng gần nhất
            if (!fromDate.HasValue)
                fromDate = DateTime.UtcNow.AddMonths(-5).Date;
            if (!toDate.HasValue)
                toDate = DateTime.UtcNow.Date;

            // Chỉ lấy CSKH: những người có tên và số điện thoại, KHÔNG có "Sale" hoặc "ADS"
            var allUsers = await _dbContext.Users
                .Where(u => u.IsActive)
                .ToListAsync();
            
            _logger.LogInformation("Tổng số users active: {Count}", allUsers.Count);
            
            // Filter CSKH: 
            // 1. FullName phải chứa số điện thoại (có chứa ít nhất 1 chữ số)
            // 2. FullName KHÔNG được chứa "sale" hoặc "ads" (case-insensitive)
            var users = allUsers
                .Where(u => u.FullName != null 
                    && u.FullName.Any(char.IsDigit) // Có số điện thoại
                    && !u.FullName.Contains("sale", StringComparison.OrdinalIgnoreCase) // Không có "sale"
                    && !u.FullName.Contains("ads", StringComparison.OrdinalIgnoreCase)) // Không có "ads"
                .OrderBy(u => u.FullName)
                .ToList();
            
            _logger.LogInformation("Số users sau khi filter (có số điện thoại, không có 'sale'/'ads'): {Count}", users.Count);

            // TẠM THỜI BỎ QUA filter theo ChannelId vì khi sync đã mặc định chỉ sync đơn Zalo
            // Không cần check channel ZALO nữa
            _logger.LogInformation("ℹ️  Bỏ qua filter theo ChannelId - tất cả orders trong database đã là đơn Zalo (đã filter khi sync).");
            
            // Debug: Đếm tổng số OrderStatusHistoriesSimple có NewStatus == "1"
            var totalStatusHistoriesWithStatus1 = await _dbContext.OrderStatusHistoriesSimple
                .Where(h => h.NewStatus == "1")
                .CountAsync();
            _logger.LogInformation("🔍 DEBUG: Tổng số OrderStatusHistoriesSimple có NewStatus='1': {Count}", totalStatusHistoriesWithStatus1);
            
            // Debug: Đếm tổng số orders trong database
            var totalOrders = await _dbContext.OrdersSimple.CountAsync();
            _logger.LogInformation("🔍 DEBUG: Tổng số orders trong database: {Count}", totalOrders);

            var report = new List<PerformanceReportItem>();
            
            _logger.LogInformation("Bắt đầu xử lý {UserCount} users để tạo báo cáo (chỉ tính orders Zalo, người tạo = người phân công)...", users.Count);

            int processedUsers = 0;
            int usersWithOrders = 0;
            int usersAddedToReport = 0;

            foreach (var user in users)
            {
                try
                {
                    processedUsers++;
                    
                    // Đảm bảo filter đúng theo tháng được chọn từ frontend
                    var dataReceivedMonthStart = fromDate.Value.Date; // Bắt đầu ngày (00:00:00)
                    var dataReceivedMonthEnd = toDate.Value.Date.AddDays(1); // Kết thúc ngày + 1 (00:00:00 ngày hôm sau)
                    
                    _logger.LogDebug("User {UserId} ({FullName}): Tính DATA NHẬN cho tháng [{MonthStart} - {MonthEnd})", 
                        user.Id, user.FullName, dataReceivedMonthStart, dataReceivedMonthEnd);
                    
                    // Tính tổng data nhận = Đếm số đơn hàng (không phải số khách)
                    // Khi status thay đổi thành "1" (Đã xác nhận) trong tháng được chọn
                    // Dựa vào thời gian thay đổi trạng thái trong order_status_history, không phải CreatedAt của order
                    // Ví dụ: Đơn tạo ngày 29/01/2026 nhưng đổi trạng thái thành "Đã xác nhận" vào 02/02/2026 
                    // thì tính vào tháng 2 (dựa vào ChangedAt = 02/02/2026)
                    // Và nhân viên được phân công từ assigning_care (UserId) - người tạo = người phân công
                    // CHỈ tính orders có nguồn Zalo (ChannelId = Zalo channel ID)
                    
                    // Debug: Đếm tổng số status histories có NewStatus == "1" cho user này
                    var userTotalStatusHistoriesWithStatus1 = await _dbContext.OrderStatusHistoriesSimple
                        .Join(_dbContext.OrdersSimple, h => h.OrderId, o => o.Id, (h, o) => new { h, o })
                        .Where(x => x.h.NewStatus == "1" && x.o.UserId == user.Id)
                        .CountAsync();
                    
                    // Debug: Đếm số orders của user
                    var userTotalOrders = await _dbContext.OrdersSimple
                        .Where(o => o.UserId == user.Id)
                        .CountAsync();
                    
                    _logger.LogInformation("🔍 DEBUG User {UserId} ({FullName}): Tổng status histories có NewStatus='1': {TotalStatus1}, Tổng orders: {TotalOrders}", 
                        user.Id, user.FullName, userTotalStatusHistoriesWithStatus1, userTotalOrders);
                    
                    // BỎ QUA filter theo ChannelId vì tất cả orders đã là Zalo (đã filter khi sync)
                    // DATA NHẬN = Đếm orders có ngày XÁC NHẬN (ChangedAt khi NewStatus == "1") trong tháng
                    // QUAN TRỌNG: Đếm theo người TẠO ĐƠN (UserId = CreatorId) để tránh tính đơn hệ thống tạo
                    var totalDataReceived = await (
                        from history in _dbContext.OrderStatusHistoriesSimple
                        join order in _dbContext.OrdersSimple on history.OrderId equals order.Id
                        where history.NewStatus == "1" 
                            && history.ChangedAt >= dataReceivedMonthStart 
                            && history.ChangedAt < dataReceivedMonthEnd
                            && order.UserId == user.Id // UserId = CreatorId (người tạo đơn, không phải người phân công)
                        select order.Id
                    )
                    .Distinct()
                    .CountAsync();
                    
                    _logger.LogInformation("User {UserId} ({FullName}): Có {Count} đơn hàng Zalo đổi trạng thái thành 'Đã xác nhận' trong tháng [{MonthStart} - {MonthEnd})", 
                        user.Id, user.FullName, totalDataReceived, dataReceivedMonthStart, dataReceivedMonthEnd);
                    
                    // Lấy danh sách orders có ngày XÁC NHẬN trong tháng (giống DATA NHẬN)
                    // SỐ ĐƠN HOÀN và SỐ ĐƠN HỦY đếm theo ngày XÁC NHẬN, không phải ngày tạo
                    // Ví dụ: Đơn tạo 28/9, xác nhận 5/10, hủy 3/11 → Tính là đơn hủy của tháng 10 (theo ngày xác nhận 5/10)
                    var confirmedOrdersInMonth = await (
                        from history in _dbContext.OrderStatusHistoriesSimple
                        join order in _dbContext.OrdersSimple on history.OrderId equals order.Id
                        where history.NewStatus == "1" 
                            && history.ChangedAt >= dataReceivedMonthStart 
                            && history.ChangedAt < dataReceivedMonthEnd
                            && order.UserId == user.Id
                        select order
                    )
                    .Distinct()
                    .ToListAsync();

                    // ĐƠN HÀNG (cho DOANH SỐ) = Đếm orders có ngày XÁC NHẬN trong tháng VÀ status hiện tại = "3" (Đã nhận)
                    // Tính dựa vào ngày XÁC NHẬN (ChangedAt khi NewStatus == "1"), không phải ngày tạo hay ngày hoàn
                    // Ví dụ: Đơn tạo 28/9, xác nhận 12/10, hoàn thành 5/11 → Tính là đơn tháng 10 (theo ngày xác nhận 12/10)
                    var totalOrdersReceived = confirmedOrdersInMonth
                        .Count(o => o.Status != null && o.Status.Trim() == "3");
                    
                    _logger.LogInformation("User {UserId} ({FullName}): Có {Count} đơn hàng có status = '3' (Đã nhận) trong số {TotalConfirmed} đơn đã xác nhận trong tháng", 
                        user.Id, user.FullName, totalOrdersReceived, confirmedOrdersInMonth.Count);

                    // SỐ ĐƠN HOÀN = Đếm orders có ngày XÁC NHẬN trong tháng VÀ status hiện tại = "5" (Đã hoàn)
                    // Đếm theo ngày XÁC NHẬN (ChangedAt khi NewStatus == "1"), không phải ngày tạo hay ngày hoàn
                    var completedOrderCount = confirmedOrdersInMonth
                        .Count(o => o.Status != null && o.Status.Trim() == "5");

                    // SỐ ĐƠN HỦY = Đếm orders có ngày XÁC NHẬN trong tháng VÀ status hiện tại = "6" hoặc "7" (Hủy)
                    // Đếm theo ngày XÁC NHẬN (ChangedAt khi NewStatus == "1"), không phải ngày tạo hay ngày hủy
                    // Kiểm tra cả status code và status_name để đảm bảo không bỏ sót
                    var cancelledOrderCount = confirmedOrdersInMonth
                        .Count(o => 
                            (o.Status != null && (o.Status.Trim() == "6" || o.Status.Trim() == "7")) ||
                            (o.StatusName != null && (
                                o.StatusName.Contains("hủy", StringComparison.OrdinalIgnoreCase) ||
                                o.StatusName.Contains("huy", StringComparison.OrdinalIgnoreCase) ||
                                o.StatusName.Contains("cancel", StringComparison.OrdinalIgnoreCase)
                            ))
                        );

                    // Lấy tất cả orders của user được TẠO trong tháng để tính các chỉ số khác (doanh thu, liệu trình)
                    var userOrders = await _dbContext.OrdersSimple
                        .Where(o => o.UserId == user.Id 
                            && o.CreatedAt >= fromDate.Value 
                            && o.CreatedAt <= toDate.Value.AddDays(1))
                        .ToListAsync();

                    // Tỉ lệ hoàn = (Số đơn hoàn / Tổng data nhận) * 100
                    var completionRate = totalDataReceived > 0 
                        ? (decimal)completedOrderCount / totalDataReceived * 100 
                        : 0;

                    // Tính doanh thu từ orders có status = "3" (Đã nhận) hoặc "5" (Đã hoàn)
                    var revenueOrders = userOrders
                        .Where(o => (o.Status != null && o.Status.Trim() == "3") || 
                                   (o.Status != null && o.Status.Trim() == "5"))
                        .ToList();
                    
                    var revenue = revenueOrders
                        .Where(o => o.TotalAmount.HasValue)
                        .Sum(o => (decimal)o.TotalAmount!.Value);

                    // TÍNH LIỆU TRÌNH (LT) + LT1, LT2, LT3, LT4
                    // QUAN TRỌNG: Tính theo NGÀY XÁC NHẬN (giống DATA NHẬN / ĐƠN HÀNG),
                    // không phải ngày tạo đơn.
                    // → Dùng các đơn ĐÃ NHẬN trong tháng (status hiện tại = "3") trong danh sách confirmedOrdersInMonth
                    var month1Start = dataReceivedMonthStart;
                    var month1End = dataReceivedMonthEnd;

                    // Chỉ tính LT trên các đơn ĐÃ NHẬN (status = "3") giống cột ĐƠN HÀNG
                    var month1Orders = confirmedOrdersInMonth
                        .Where(o => o.Status != null && o.Status.Trim() == "3")
                        .ToList();

                    // LT: trong các đơn được XÁC NHẬN trong tháng, chọn các đơn:
                    // - Tổng giá trị > 1.500.000 (API trả 1500000, lưu DB chia 100 → > 15000)
                    // - Không chứa sản phẩm tên "Cước vận chuyển"
                    // - Có > 3 sản phẩm (tính theo số tên sản phẩm khác nhau trong đơn)
                    var lt = 0;

                    if (month1Orders.Count > 0)
                    {
                        var orderIds = month1Orders.Select(o => o.Id).ToList();
                        var allOrderItems = await _dbContext.OrderItemsSimple
                            .Where(oi => orderIds.Contains(oi.OrderId))
                            .Include(oi => oi.Product)
                            .ToListAsync();

                        var orderItemsDict = allOrderItems
                            .GroupBy(oi => oi.OrderId)
                            .ToDictionary(g => g.Key, g => g.ToList());

                        var minTotalAmount = 1500000m / 100m; // 15000 trong DB
                        var shippingFeeProductName = "Cước vận chuyển";

                        foreach (var order in month1Orders)
                        {
                            if (!order.TotalAmount.HasValue || order.TotalAmount.Value <= minTotalAmount)
                            {
                                continue;
                            }

                            if (!orderItemsDict.TryGetValue(order.Id, out var orderItems) || orderItems.Count == 0)
                            {
                                continue;
                            }

                            // Bỏ các đơn có sản phẩm "Cước vận chuyển"
                            var hasShippingFee = orderItems.Any(oi =>
                                oi.Product != null &&
                                !string.IsNullOrEmpty(oi.Product.Name) &&
                                oi.Product.Name.Contains(shippingFeeProductName, StringComparison.OrdinalIgnoreCase));

                            if (hasShippingFee)
                            {
                                continue;
                            }

                            // Đếm số tên sản phẩm khác nhau
                            var productCount = orderItems
                                .Where(oi => oi.Product != null && !string.IsNullOrEmpty(oi.Product.Name))
                                .Select(oi => oi.Product!.Name!.Trim())
                                .Distinct()
                                .Count();

                            // Điều kiện mới: >= 3 sản phẩm khác nhau
                            if (productCount >= 3)
                            {
                                lt++;
                            }
                        }
                    }

                    // LT1–LT4: Đếm đơn thứ 2, 3, 4, 5 của từng customer trong tháng đầu (logic cũ)
                    var customerOrderSequences = month1Orders
                        .Where(o => o.CustomerId.HasValue)
                        .GroupBy(o => o.CustomerId!.Value)
                        .Select(g => new
                        {
                            CustomerId = g.Key,
                            Orders = g.OrderBy(o => o.CreatedAt).ToList()
                        })
                        .ToList();

                    var lt1 = customerOrderSequences.Count(c => c.Orders.Count >= 2); // Đơn thứ 2
                    var lt2 = customerOrderSequences.Count(c => c.Orders.Count >= 3); // Đơn thứ 3
                    var lt3 = customerOrderSequences.Count(c => c.Orders.Count >= 4); // Đơn thứ 4
                    var lt4 = customerOrderSequences.Count(c => c.Orders.Count >= 5); // Đơn thứ 5

                    if (totalDataReceived > 0)
                    {
                        usersWithOrders++;
                    }
                    
                    report.Add(new PerformanceReportItem
                    {
                        Stt = report.Count + 1,
                        UserId = user.Id,
                        FullName = user.FullName ?? "Chưa có tên",
                        TotalDataReceived = totalDataReceived,
                        TotalOrdersReceived = totalOrdersReceived, // ĐƠN HÀNG cho DOANH SỐ: đơn có ngày xác nhận trong tháng và status = "3" (Đã nhận)
                        CompletedOrders = completedOrderCount,
                        CancelledOrders = cancelledOrderCount,
                        CompletionRate = completionRate,
                        Lt = lt,
                        Revenue = revenue,
                        Lt1 = lt1,
                        Lt2 = lt2,
                        Lt3 = lt3,
                        Lt4 = lt4,
                        ConversionRateMonth1 = 0,
                        ConversionRateMonth2 = 0,
                        ConversionRateMonth3 = 0,
                        ConversionRateMonth4 = 0,
                        Month1 = null,
                        Month2 = null,
                        Month3 = null,
                        Month4 = null,
                        Month5 = null
                    });
                    usersAddedToReport++;
                }
                catch (Exception userEx)
                {
                    _logger.LogError(userEx, "❌ Lỗi khi xử lý user {UserId} ({FullName}): {Message}\nStackTrace: {StackTrace}", 
                        user.Id, user.FullName ?? "N/A", userEx.Message, userEx.StackTrace);
                    continue;
                }
            }

            _logger.LogInformation("✅ Hoàn thành tạo báo cáo: Đã xử lý {ProcessedUsers}/{TotalUsers} users, {UsersWithOrders} users có orders, {UsersAddedToReport} users được thêm vào report", 
                processedUsers, users.Count, usersWithOrders, usersAddedToReport);
            
            return Ok(new
            {
                FromDate = fromDate.Value,
                ToDate = toDate.Value,
                Data = report
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy báo cáo hiệu suất: {Message}\n{StackTrace}", ex.Message, ex.StackTrace);
            return StatusCode(500, new { 
                Error = "Lỗi khi lấy báo cáo hiệu suất", 
                Message = ex.Message,
                InnerException = ex.InnerException?.Message
            });
        }
    }

    /// <summary>
    /// Debug endpoint để kiểm tra dữ liệu DATA NHẬN cho một user cụ thể
    /// </summary>
    [HttpGet("debug-data-received")]
    public async Task<IActionResult> DebugDataReceived(
        [FromQuery] string? userFullName = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        try
        {
            if (!fromDate.HasValue || !toDate.HasValue)
            {
                var now = DateTime.UtcNow;
                fromDate = new DateTime(now.Year, now.Month, 1);
                toDate = new DateTime(now.Year, now.Month, DateTime.DaysInMonth(now.Year, now.Month), 23, 59, 59);
            }

            var dataReceivedMonthStart = fromDate.Value.Date;
            var dataReceivedMonthEnd = toDate.Value.Date.AddDays(1);

            // Tìm user
            User? user = null;
            if (!string.IsNullOrEmpty(userFullName))
            {
                user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.FullName != null && u.FullName.Contains(userFullName));
            }

            if (user == null)
            {
                return BadRequest(new { Error = "Không tìm thấy user. Vui lòng cung cấp userFullName." });
            }

            // BỎ QUA filter theo Channel Zalo vì tất cả orders đã là Zalo (đã filter khi sync)
            var totalDataReceivedWithChannelFilter = await (
                from history in _dbContext.OrderStatusHistoriesSimple
                join order in _dbContext.OrdersSimple on history.OrderId equals order.Id
                where history.NewStatus == "1" 
                    && history.ChangedAt >= dataReceivedMonthStart 
                    && history.ChangedAt < dataReceivedMonthEnd
                    && order.UserId == user.Id
                select order.Id
            )
            .Distinct()
            .CountAsync();

            // Lấy chi tiết một số orders để kiểm tra
            var sampleOrders = await (
                from history in _dbContext.OrderStatusHistoriesSimple
                join order in _dbContext.OrdersSimple on history.OrderId equals order.Id
                where history.NewStatus == "1" 
                    && history.ChangedAt >= dataReceivedMonthStart 
                    && history.ChangedAt < dataReceivedMonthEnd
                    && order.UserId == user.Id
                select new
                {
                    OrderId = order.Id,
                    PancakeOrderId = order.PancakeOrderId,
                    Status = order.Status,
                    ChannelId = order.ChannelId,
                    CreatedAt = order.CreatedAt,
                    ChangedAt = history.ChangedAt,
                    NewStatus = history.NewStatus
                }
            )
            .Take(10)
            .ToListAsync();

            return Ok(new
            {
                User = new
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Email = user.Email
                },
                DateRange = new
                {
                    From = dataReceivedMonthStart,
                    To = dataReceivedMonthEnd
                },
                Counts = new
                {
                    TotalDataReceivedWithChannelFilter = totalDataReceivedWithChannelFilter
                },
                SampleOrders = sampleOrders
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi debug DATA NHẬN: {Message}", ex.Message);
            return StatusCode(500, new { Error = ex.Message, StackTrace = ex.StackTrace });
        }
    }
}

public class PerformanceReportItem
{
    public int Stt { get; set; }
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public int TotalDataReceived { get; set; }
    public int TotalOrdersReceived { get; set; } // ĐƠN HÀNG cho DOANH SỐ: đơn có ngày xác nhận trong tháng và status = "3" (Đã nhận)
    public int DistinctCustomers { get; set; }
    public int CompletedOrders { get; set; }
    public int CancelledOrders { get; set; }
    public decimal CompletionRate { get; set; }
    public int Lt { get; set; } // Liệu trình: >3 sản phẩm, không có "Cước vận chuyển", TotalAmount > 1.500.000
    public int LtLe { get; set; } // LT Lẻ: đếm orders có lt_type = 'ODD' và tick = 0
    public int Lt12 { get; set; } // LT 1/2: đếm orders có lt_type = 'HALF' và tick = 0
    public int Lt1 { get; set; } // Đơn thứ 2
    public int Lt2 { get; set; } // Đơn thứ 3
    public int Lt3 { get; set; } // Đơn thứ 4
    public int Lt4 { get; set; } // Đơn thứ 5
    /// <summary>Doanh thu (prepaid + cod) các đơn status=3 thuộc LT Lẻ (ODD).</summary>
    public decimal DtLtLe { get; set; }
    /// <summary>Doanh thu các đơn status=3 thuộc LT 1/2 (HALF).</summary>
    public decimal DtLt12 { get; set; }
    public decimal DtLt1 { get; set; }
    public decimal DtLt2 { get; set; }
    public decimal DtLt3 { get; set; }
    public decimal DtLt4 { get; set; }
    public decimal Revenue { get; set; }
    public decimal ConversionRateMonth1 { get; set; }
    public decimal ConversionRateMonth2 { get; set; }
    public decimal ConversionRateMonth3 { get; set; }
    public decimal ConversionRateMonth4 { get; set; }
    public MonthData? Month1 { get; set; }
    public MonthData? Month2 { get; set; }
    public MonthData? Month3 { get; set; }
    public MonthData? Month4 { get; set; }
    public MonthData? Month5 { get; set; }
}

public class MonthData
{
    public int Month { get; set; }
    public decimal ConversionRate { get; set; }
    public int Course2 { get; set; }
    public int Course3 { get; set; }
    public int Course4 { get; set; }
    public int Course5 { get; set; }
    public int FinalCourse { get; set; }
    public int CustomersNotUpsold { get; set; }
}
