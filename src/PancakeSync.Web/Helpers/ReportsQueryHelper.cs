using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities;
using PancakeSync.Core.Entities.MariaDB;
using PancakeSync.Infrastructure.Data;
// Alias để tránh ambiguous reference
using PgOrder = PancakeSync.Core.Entities.OrderSimple;
using MariaOrder = PancakeSync.Core.Entities.MariaDB.Order;
using PgOrderItem = PancakeSync.Core.Entities.OrderItemSimple;
using MariaOrderItem = PancakeSync.Core.Entities.MariaDB.OrderItem;

namespace PancakeSync.Web.Helpers;

/// <summary>
/// Helper class để query dữ liệu từ cả PostgreSQL và MariaDB schemas
/// </summary>
public class ReportsQueryHelper
{
    private readonly SyncDbContext? _dbContext;
    private readonly MariaDBSyncDbContext? _mariaDbContext;
    private readonly bool _isMariaDB;
    private readonly ILogger<ReportsQueryHelper> _logger;

    public ReportsQueryHelper(
        SyncDbContext? dbContext,
        MariaDBSyncDbContext? mariaDbContext,
        DatabaseConfig dbConfig,
        ILogger<ReportsQueryHelper> logger)
    {
        _dbContext = dbContext;
        _mariaDbContext = mariaDbContext;
        _isMariaDB = dbConfig.Provider.Equals("MariaDB", StringComparison.OrdinalIgnoreCase) 
                     || dbConfig.Provider.Equals("MySQL", StringComparison.OrdinalIgnoreCase);
        _logger = logger;
    }

    /// <summary>
    /// Lấy danh sách users (CSKH) từ database
    /// </summary>
    public async Task<List<object>> GetUsersAsync()
    {
        if (_isMariaDB && _mariaDbContext != null)
        {
            var users = await _mariaDbContext.PosUsers
                .ToListAsync();
            
            return users
                .Where(u => u.Name != null 
                    && u.Name.Any(char.IsDigit) // Có số điện thoại
                    && !u.Name.Contains("sale", StringComparison.OrdinalIgnoreCase)
                    && !u.Name.Contains("ads", StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.Name)
                .Select(u => new { Id = u.Id, FullName = u.Name, Email = u.Email })
                .Cast<object>()
                .ToList();
        }
        else if (_dbContext != null)
        {
            var users = await _dbContext.Users
                .Where(u => u.IsActive)
                .ToListAsync();
            
            return users
                .Where(u => u.FullName != null 
                    && u.FullName.Any(char.IsDigit)
                    && !u.FullName.Contains("sale", StringComparison.OrdinalIgnoreCase)
                    && !u.FullName.Contains("ads", StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.FullName)
                .Select(u => new { Id = u.Id, FullName = u.FullName, Email = u.Email })
                .Cast<object>()
                .ToList();
        }
        
        throw new InvalidOperationException("No database context available");
    }

    /// <summary>
    /// Đếm số orders được xác nhận trong tháng cho một user
    /// </summary>
    public async Task<int> CountConfirmedOrdersInMonthAsync(object userId, DateTime monthStart, DateTime monthEnd)
    {
        if (_isMariaDB && _mariaDbContext != null)
        {
            var userIdStr = userId.ToString() ?? string.Empty;
            return await (
                from history in _mariaDbContext.OrderStatusHistories
                join order in _mariaDbContext.Orders on history.OrderId equals order.Id
                where history.NewStatus == 1 // Integer
                    && history.UpdatedAt >= monthStart // Tên cột khác
                    && history.UpdatedAt < monthEnd
                    && order.CreatorId == userIdStr // String FK
                select order.Id
            )
            .Distinct()
            .CountAsync();
        }
        else if (_dbContext != null)
        {
            var userIdGuid = (Guid)userId;
            return await (
                from history in _dbContext.OrderStatusHistoriesSimple
                join order in _dbContext.OrdersSimple on history.OrderId equals order.Id
                where history.NewStatus == "1" // String
                    && history.ChangedAt >= monthStart
                    && history.ChangedAt < monthEnd
                    && order.UserId == userIdGuid // Guid FK
                select order.Id
            )
            .Distinct()
            .CountAsync();
        }
        
        throw new InvalidOperationException("No database context available");
    }

    /// <summary>
    /// Lấy danh sách orders được xác nhận trong tháng cho một user
    /// </summary>
    public async Task<List<object>> GetConfirmedOrdersInMonthAsync(object userId, DateTime monthStart, DateTime monthEnd)
    {
        if (_isMariaDB && _mariaDbContext != null)
        {
            var userIdStr = userId.ToString() ?? string.Empty;
            var orders = await (
                from history in _mariaDbContext.OrderStatusHistories
                join order in _mariaDbContext.Orders on history.OrderId equals order.Id
                where history.NewStatus == 1
                    && history.UpdatedAt >= monthStart
                    && history.UpdatedAt < monthEnd
                    && order.CreatorId == userIdStr
                select order
            )
            .Distinct()
            .ToListAsync();
            
            return orders.Cast<object>().ToList();
        }
        else if (_dbContext != null)
        {
            var userIdGuid = (Guid)userId;
            var orders = await (
                from history in _dbContext.OrderStatusHistoriesSimple
                join order in _dbContext.OrdersSimple on history.OrderId equals order.Id
                where history.NewStatus == "1"
                    && history.ChangedAt >= monthStart
                    && history.ChangedAt < monthEnd
                    && order.UserId == userIdGuid
                select order
            )
            .Distinct()
            .ToListAsync();
            
            return orders.Cast<object>().ToList();
        }
        
        throw new InvalidOperationException("No database context available");
    }

    /// <summary>
    /// Đếm số orders có status cụ thể từ danh sách orders đã xác nhận
    /// </summary>
    public int CountOrdersByStatus(List<object> confirmedOrders, string status)
    {
        if (_isMariaDB)
        {
            var orders = confirmedOrders.Cast<MariaOrder>().ToList();
            var statusInt = int.Parse(status);
            return orders.Count(o => o.Status == statusInt);
        }
        else
        {
            var orders = confirmedOrders.Cast<PgOrder>().ToList();
            return orders.Count(o => o.Status != null && o.Status.Trim() == status);
        }
    }

    /// <summary>
    /// Lấy order items cho các orders
    /// </summary>
    public async Task<Dictionary<object, List<object>>> GetOrderItemsAsync(List<object> orderIds)
    {
        if (_isMariaDB && _mariaDbContext != null)
        {
            var orderIdsLong = orderIds.Cast<long>().ToList();
            var allOrderItems = await _mariaDbContext.OrderItems
                .Where(oi => orderIdsLong.Contains(oi.OrderId))
                .Include(oi => oi.Variation)
                    .ThenInclude(v => v!.Product!)
                .ToListAsync();

            var dict = new Dictionary<object, List<object>>();
            foreach (var item in allOrderItems)
            {
                if (!dict.ContainsKey(item.OrderId))
                {
                    dict[item.OrderId] = new List<object>();
                }
                dict[item.OrderId].Add(item);
            }
            return dict;
        }
        else if (_dbContext != null)
        {
            var orderIdsGuid = orderIds.Cast<Guid>().ToList();
            var allOrderItems = await _dbContext.OrderItemsSimple
                .Where(oi => orderIdsGuid.Contains(oi.OrderId))
                .Include(oi => oi.Product)
                .ToListAsync();

            var dict = new Dictionary<object, List<object>>();
            foreach (var item in allOrderItems)
            {
                if (!dict.ContainsKey(item.OrderId))
                {
                    dict[item.OrderId] = new List<object>();
                }
                dict[item.OrderId].Add(item);
            }
            return dict;
        }
        
        throw new InvalidOperationException("No database context available");
    }

    /// <summary>
    /// Lấy product name từ order item
    /// </summary>
    public string? GetProductName(object orderItem)
    {
        if (_isMariaDB)
        {
            var item = orderItem as MariaOrderItem;
            return item?.Variation?.Product?.Name ?? item?.VariationName;
        }
        else
        {
            var item = orderItem as PgOrderItem;
            return item?.Product?.Name;
        }
    }

    /// <summary>
    /// Lấy TotalAmount từ order
    /// </summary>
    public decimal? GetTotalAmount(object order)
    {
        if (_isMariaDB)
        {
            var o = order as MariaOrder;
            return o?.TotalPrice;
        }
        else
        {
            var o = order as PgOrder;
            return o?.TotalAmount;
        }
    }

    /// <summary>
    /// Kiểm tra order có status cụ thể không
    /// </summary>
    public bool HasStatus(object order, string status)
    {
        if (_isMariaDB)
        {
            var o = order as MariaOrder;
            var statusInt = int.Parse(status);
            return o != null && o.Status == statusInt;
        }
        else
        {
            var o = order as PgOrder;
            return o != null && o.Status != null && o.Status.Trim() == status;
        }
    }

    /// <summary>
    /// Lấy CustomerId từ order
    /// </summary>
    public object? GetCustomerId(object order)
    {
        if (_isMariaDB)
        {
            var o = order as MariaOrder;
            return o?.CustomerId;
        }
        else
        {
            var o = order as PgOrder;
            return o?.CustomerId;
        }
    }

    /// <summary>
    /// Lấy CreatedAt từ order
    /// </summary>
    public DateTime? GetCreatedAt(object order)
    {
        if (_isMariaDB)
        {
            var o = order as MariaOrder;
            return o?.InsertedAt;
        }
        else
        {
            var o = order as PgOrder;
            return o?.CreatedAt;
        }
    }

    /// <summary>
    /// Tính doanh thu từ orders
    /// </summary>
    public decimal CalculateRevenue(List<object> orders)
    {
        if (_isMariaDB)
        {
            var orderList = orders.Cast<MariaOrder>().ToList();
            return orderList
                .Where(o => (o.Status == 3 || o.Status == 5))
                .Sum(o => o.TotalPrice);
        }
        else
        {
            var orderList = orders.Cast<OrderSimple>().ToList();
            return orderList
                .Where(o => (o.Status != null && (o.Status.Trim() == "3" || o.Status.Trim() == "5")))
                .Where(o => o.TotalAmount.HasValue)
                .Sum(o => (decimal)o.TotalAmount!.Value);
        }
    }
}

