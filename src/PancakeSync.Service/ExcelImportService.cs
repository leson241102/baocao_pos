using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Entities;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Data;
using ClosedXML.Excel;

namespace PancakeSync.Service;

/// <summary>
/// Service để import dữ liệu từ Excel vào database
/// </summary>
public class ExcelImportService : IExcelImportService
{
    private readonly SyncDbContext _dbContext;
    private readonly ILogger<ExcelImportService> _logger;

    public ExcelImportService(SyncDbContext dbContext, ILogger<ExcelImportService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<ExcelImportResult> ImportFromExcelAsync(Stream fileStream, CancellationToken cancellationToken = default)
    {
        var result = new ExcelImportResult();

        try
        {
            using var workbook = new XLWorkbook(fileStream);
            var worksheet = workbook.Worksheet(1); // Lấy sheet đầu tiên

            if (worksheet == null)
            {
                result.Errors.Add("Không tìm thấy worksheet trong file Excel");
                return result;
            }

            // Đọc header row (dòng 1)
            var headerRow = worksheet.Row(1);
            var headers = new Dictionary<string, int>();
            
            var lastColumnUsed = worksheet.LastColumnUsed();
            var lastColumn = lastColumnUsed?.ColumnNumber() ?? 0;
            for (int col = 1; col <= lastColumn; col++)
            {
                var headerValue = headerRow.Cell(col).GetString().Trim();
                if (!string.IsNullOrEmpty(headerValue))
                {
                    headers[headerValue.ToLower()] = col;
                }
            }

            _logger.LogInformation("📋 Đã đọc {Count} cột từ Excel: {Headers}", 
                headers.Count, string.Join(", ", headers.Keys));

            // Validate các cột bắt buộc
            var requiredColumns = new[] { "pancake_order_id", "status", "inserted_at" };
            var missingColumns = requiredColumns.Where(c => !headers.ContainsKey(c)).ToList();
            
            if (missingColumns.Any())
            {
                result.Errors.Add($"Thiếu các cột bắt buộc: {string.Join(", ", missingColumns)}");
                return result;
            }

            // Đọc dữ liệu từ dòng 2 trở đi
            var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;
            result.TotalRows = lastRow - 1; // Trừ header row

            _logger.LogInformation("📊 Bắt đầu import {TotalRows} dòng dữ liệu...", result.TotalRows);

            // Load các dữ liệu tham chiếu vào memory để tránh N+1 queries
            var existingUsers = await _dbContext.Users.ToListAsync(cancellationToken);
            var usersDict = existingUsers.ToDictionary(
                u => (u.FullName ?? "").ToLower() + "|" + (u.Email ?? "").ToLower(),
                u => u
            );

            var existingCustomers = await _dbContext.CustomersSimple.ToListAsync(cancellationToken);
            var customersDict = existingCustomers.ToDictionary(
                c => (c.Phone ?? "").ToLower(),
                c => c,
                StringComparer.OrdinalIgnoreCase
            );

            var existingOrders = await _dbContext.OrdersSimple
                .Select(o => o.PancakeOrderId)
                .ToListAsync(cancellationToken);
            var existingOrdersSet = new HashSet<string>(existingOrders, StringComparer.OrdinalIgnoreCase);

            // Batch processing: xử lý từng batch 100 dòng
            const int batchSize = 100;
            var ordersToAdd = new List<OrderSimple>();
            var customersToAdd = new List<CustomerSimple>();
            var statusHistoriesData = new List<(OrderSimple Order, OrderStatusHistorySimple History)>();
            var newUsersDict = new Dictionary<string, User>();

            for (int row = 2; row <= lastRow; row++)
            {
                try
                {
                    var order = await ParseOrderRowAsync(worksheet, row, headers, usersDict, newUsersDict, 
                        customersDict, existingOrdersSet, cancellationToken);
                    
                    if (order != null)
                    {
                        ordersToAdd.Add(order);

                        // Parse status history nếu có (lưu lại để map OrderId sau khi save)
                        if (headers.ContainsKey("status_changed_at") && headers.ContainsKey("new_status"))
                        {
                            var statusHistory = ParseStatusHistoryRow(worksheet, row, headers, order);
                            if (statusHistory != null)
                            {
                                statusHistoriesData.Add((order, statusHistory));
                            }
                        }

                        // Thêm customer mới nếu có
                        if (order.CustomerId.HasValue)
                        {
                            var customer = ParseCustomerRow(worksheet, row, headers);
                            if (customer != null && !customersDict.ContainsKey((customer.Phone ?? "").ToLower()))
                            {
                                customersToAdd.Add(customer);
                                customersDict[(customer.Phone ?? "").ToLower()] = customer;
                            }
                        }
                    }

                    // Save batch khi đủ 100 dòng
                    if (ordersToAdd.Count >= batchSize)
                    {
                        await SaveBatchAsync(ordersToAdd, customersToAdd, statusHistoriesData, newUsersDict, cancellationToken);
                        result.SuccessRows += ordersToAdd.Count;
                        ordersToAdd.Clear();
                        customersToAdd.Clear();
                        statusHistoriesData.Clear();
                    }
                }
                catch (Exception ex)
                {
                    result.ErrorRows++;
                    result.Errors.Add($"Dòng {row}: {ex.Message}");
                    _logger.LogWarning(ex, "Lỗi khi parse dòng {Row}", row);
                }
            }

            // Save batch cuối cùng
            if (ordersToAdd.Any())
            {
                await SaveBatchAsync(ordersToAdd, customersToAdd, statusHistoriesData, newUsersDict, cancellationToken);
                result.SuccessRows += ordersToAdd.Count;
            }

            _logger.LogInformation("✅ Hoàn thành import: {SuccessRows}/{TotalRows} dòng thành công, {ErrorRows} dòng lỗi", 
                result.SuccessRows, result.TotalRows, result.ErrorRows);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi import Excel: {Message}", ex.Message);
            result.Errors.Add($"Lỗi khi đọc file Excel: {ex.Message}");
            return result;
        }
    }

    private Task<OrderSimple?> ParseOrderRowAsync(
        IXLWorksheet worksheet, 
        int row, 
        Dictionary<string, int> headers,
        Dictionary<string, User> usersDict,
        Dictionary<string, User> newUsersDict,
        Dictionary<string, CustomerSimple> customersDict,
        HashSet<string> existingOrdersSet,
        CancellationToken cancellationToken)
    {
        try
        {
            var pancakeOrderId = GetCellValue(worksheet, row, headers, "pancake_order_id");
            if (string.IsNullOrEmpty(pancakeOrderId))
            {
                return null; // Bỏ qua dòng không có pancake_order_id
            }

            // Kiểm tra order đã tồn tại chưa
            if (existingOrdersSet.Contains(pancakeOrderId))
            {
                _logger.LogDebug("Order {PancakeOrderId} đã tồn tại, bỏ qua", pancakeOrderId);
                return null;
            }

            var order = new OrderSimple
            {
                PancakeOrderId = pancakeOrderId,
                OrderCode = headers.ContainsKey("order_code") ? GetCellValue(worksheet, row, headers, "order_code") : null,
                Status = GetCellValue(worksheet, row, headers, "status"),
                StatusName = GetCellValue(worksheet, row, headers, "status_name"),
                SubStatus = GetCellValue(worksheet, row, headers, "sub_status"),
                TotalAmount = GetDecimalValue(worksheet, row, headers, "total_amount"),
                ShippingFee = GetDecimalValue(worksheet, row, headers, "shipping_fee"),
                Discount = GetDecimalValue(worksheet, row, headers, "discount"),
                CodAmount = GetDecimalValue(worksheet, row, headers, "cod_amount"),
                MoneyToCollect = GetDecimalValue(worksheet, row, headers, "money_to_collect"),
                DisplayId = GetIntValue(worksheet, row, headers, "display_id"),
                CustomId = GetCellValue(worksheet, row, headers, "custom_id"),
                SystemId = GetIntValue(worksheet, row, headers, "system_id"),
                OrderCurrency = GetCellValue(worksheet, row, headers, "order_currency") ?? "VND",
                TotalQuantity = GetIntValue(worksheet, row, headers, "total_quantity"),
                Tax = GetDecimalValue(worksheet, row, headers, "tax"),
                FeeMarketplace = GetDecimalValue(worksheet, row, headers, "fee_marketplace"),
                OrderSources = GetCellValue(worksheet, row, headers, "order_sources"),
                OrderSourcesName = GetCellValue(worksheet, row, headers, "order_sources_name"),
                AccountName = GetCellValue(worksheet, row, headers, "account_name"),
                InsertedAt = GetDateTimeValue(worksheet, row, headers, "inserted_at"),
                CreatedAt = GetDateTimeValue(worksheet, row, headers, "created_at") ?? DateTime.UtcNow,
                UpdatedAt = GetDateTimeValue(worksheet, row, headers, "updated_at") ?? DateTime.UtcNow,
                PaidAt = GetDateTimeValue(worksheet, row, headers, "paid_at"),
                PickedUpAt = GetDateTimeValue(worksheet, row, headers, "picked_up_at"),
                LastUpdateStatusAt = GetDateTimeValue(worksheet, row, headers, "last_update_status_at"),
            };

            // Map Customer
            var customerPhone = GetCellValue(worksheet, row, headers, "customer_phone");
            if (!string.IsNullOrEmpty(customerPhone))
            {
                var customerKey = customerPhone.ToLower();
                if (customersDict.TryGetValue(customerKey, out var existingCustomer))
                {
                    order.CustomerId = existingCustomer.Id;
                }
                else
                {
                    // Sẽ tạo customer mới trong SaveBatchAsync
                    var newCustomer = ParseCustomerRow(worksheet, row, headers);
                    if (newCustomer != null)
                    {
                        order.CustomerId = newCustomer.Id;
                    }
                }
            }

            // Map User (assigning_care)
            var userFullName = GetCellValue(worksheet, row, headers, "user_full_name");
            var userEmail = GetCellValue(worksheet, row, headers, "user_email");
            if (!string.IsNullOrEmpty(userFullName) || !string.IsNullOrEmpty(userEmail))
            {
                var userKey = (userFullName ?? "").ToLower() + "|" + (userEmail ?? "").ToLower();
                if (usersDict.TryGetValue(userKey, out var existingUser))
                {
                    order.UserId = existingUser.Id;
                }
                else if (newUsersDict.TryGetValue(userKey, out var newUser))
                {
                    order.UserId = newUser.Id;
                }
                else
                {
                    // Tạo user mới
                    var user = new User
                    {
                        FullName = userFullName,
                        Email = userEmail,
                        IsActive = true
                    };
                    newUsersDict[userKey] = user;
                    order.UserId = user.Id;
                }
            }

            return Task.FromResult<OrderSimple?>(order);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Lỗi khi parse order ở dòng {Row}", row);
            throw;
        }
    }

    private CustomerSimple? ParseCustomerRow(IXLWorksheet worksheet, int row, Dictionary<string, int> headers)
    {
        var phone = GetCellValue(worksheet, row, headers, "customer_phone");
        if (string.IsNullOrEmpty(phone))
        {
            return null;
        }

        return new CustomerSimple
        {
            FullName = GetCellValue(worksheet, row, headers, "customer_full_name"),
            Phone = phone,
            Email = GetCellValue(worksheet, row, headers, "customer_email"),
            FacebookId = GetCellValue(worksheet, row, headers, "customer_facebook_id"),
            Address = GetCellValue(worksheet, row, headers, "customer_address"),
        };
    }

    private OrderStatusHistorySimple? ParseStatusHistoryRow(
        IXLWorksheet worksheet, 
        int row, 
        Dictionary<string, int> headers,
        OrderSimple order)
    {
        var changedAt = GetDateTimeValue(worksheet, row, headers, "status_changed_at");
        var newStatus = GetCellValue(worksheet, row, headers, "new_status");

        if (!changedAt.HasValue || string.IsNullOrEmpty(newStatus))
        {
            return null;
        }

        return new OrderStatusHistorySimple
        {
            OrderId = order.Id, // OrderId sẽ được update sau khi order được save
            NewStatus = newStatus,
            OldStatus = GetCellValue(worksheet, row, headers, "old_status"),
            ChangedAt = changedAt.Value,
            Note = GetCellValue(worksheet, row, headers, "status_note"),
        };
    }

    private async Task SaveBatchAsync(
        List<OrderSimple> orders,
        List<CustomerSimple> customers,
        List<(OrderSimple Order, OrderStatusHistorySimple History)> statusHistoriesData,
        Dictionary<string, User> newUsers,
        CancellationToken cancellationToken)
    {
        if (newUsers.Any())
        {
            await _dbContext.Users.AddRangeAsync(newUsers.Values, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("✅ Đã thêm {Count} users mới", newUsers.Count);
        }

        if (customers.Any())
        {
            await _dbContext.CustomersSimple.AddRangeAsync(customers, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("✅ Đã thêm {Count} customers mới", customers.Count);
        }

        if (orders.Any())
        {
            await _dbContext.OrdersSimple.AddRangeAsync(orders, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("✅ Đã thêm {Count} orders mới", orders.Count);
        }

        if (statusHistoriesData.Any())
        {
            // Update OrderId cho status histories sau khi orders đã được save
            var statusHistories = new List<OrderStatusHistorySimple>();
            var orderIdMap = orders.ToDictionary(o => o.PancakeOrderId, o => o.Id);
            
            foreach (var (order, history) in statusHistoriesData)
            {
                if (orderIdMap.TryGetValue(order.PancakeOrderId, out var orderId))
                {
                    history.OrderId = orderId;
                    statusHistories.Add(history);
                }
            }

            if (statusHistories.Any())
            {
                await _dbContext.OrderStatusHistoriesSimple.AddRangeAsync(statusHistories, cancellationToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("✅ Đã thêm {Count} status histories mới", statusHistories.Count);
            }
        }
    }

    // Helper methods
    private string? GetCellValue(IXLWorksheet worksheet, int row, Dictionary<string, int> headers, string columnName)
    {
        if (!headers.TryGetValue(columnName.ToLower(), out var col))
            return null;

        var cell = worksheet.Cell(row, col);
        var value = cell.GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private decimal? GetDecimalValue(IXLWorksheet worksheet, int row, Dictionary<string, int> headers, string columnName)
    {
        if (!headers.TryGetValue(columnName.ToLower(), out var col))
            return null;

        var cell = worksheet.Cell(row, col);
        if (cell.IsEmpty())
            return null;

        if (cell.DataType == XLDataType.Number)
            return (decimal)cell.GetDouble();

        if (decimal.TryParse(cell.GetString(), out var result))
            return result;

        return null;
    }

    private int? GetIntValue(IXLWorksheet worksheet, int row, Dictionary<string, int> headers, string columnName)
    {
        if (!headers.TryGetValue(columnName.ToLower(), out var col))
            return null;

        var cell = worksheet.Cell(row, col);
        if (cell.IsEmpty())
            return null;

        if (cell.DataType == XLDataType.Number)
            return (int)cell.GetDouble();

        if (int.TryParse(cell.GetString(), out var result))
            return result;

        return null;
    }

    private DateTime? GetDateTimeValue(IXLWorksheet worksheet, int row, Dictionary<string, int> headers, string columnName)
    {
        if (!headers.TryGetValue(columnName.ToLower(), out var col))
            return null;

        var cell = worksheet.Cell(row, col);
        if (cell.IsEmpty())
            return null;

        if (cell.DataType == XLDataType.DateTime)
            return cell.GetDateTime();

        var stringValue = cell.GetString();
        if (string.IsNullOrWhiteSpace(stringValue))
            return null;

        // Thử parse các format phổ biến
        if (DateTime.TryParse(stringValue, out var result))
            return result;

        return null;
    }
}

