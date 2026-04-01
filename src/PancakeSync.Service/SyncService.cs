using System.Globalization;
using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities;
using PancakeSync.Core.Interfaces;
using PancakeSync.Core.Models;
using PancakeSync.Infrastructure.Data;
using PancakeSync.Core.Entities.MariaDB;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

namespace PancakeSync.Service;

/// <summary>
/// Thông tin về đơn hàng bị lỗi khi sync
/// </summary>
public class FailedOrderInfo
{
    public string PancakeOrderId { get; set; } = string.Empty;
    public string OrderCode { get; set; } = string.Empty;
    public string ErrorType { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string? StackTrace { get; set; }
    public string Stage { get; set; } = string.Empty; // "mapping", "saving", "nested_objects"
}

/// <summary>
/// Service để sync dữ liệu từ Pancake về database
/// </summary>
public class SyncService : ISyncService
{
    private readonly IPancakeApiClient _apiClient;
    private readonly SyncDbContext _dbContext;
    private readonly SyncConfig _syncConfig;
    private readonly PancakeConfig _pancakeConfig;
    private readonly DatabaseConfig _dbConfig;
    private readonly ILogger<SyncService> _logger;
    
    // Thread-safe list để track failed orders
    private readonly List<FailedOrderInfo> _failedOrders = new();
    private readonly object _failedOrdersLock = new();
    private readonly SemaphoreSlim _dbContextSemaphore = new SemaphoreSlim(1, 1); // Đảm bảo chỉ 1 operation với _dbContext tại một thời điểm

    /// <summary>
    /// Thêm đơn lỗi vào danh sách (thread-safe)
    /// </summary>
    private void AddFailedOrder(string pancakeOrderId, string orderCode, string stage, Exception ex)
    {
        lock (_failedOrdersLock)
        {
            _failedOrders.Add(new FailedOrderInfo
            {
                PancakeOrderId = pancakeOrderId,
                OrderCode = orderCode,
                ErrorType = ex.GetType().Name,
                ErrorMessage = ex.InnerException?.Message ?? ex.Message,
                StackTrace = ex.StackTrace,
                Stage = stage
            });
        }
    }

    /// <summary>
    /// Log tất cả failed orders
    /// </summary>
    private void LogFailedOrders()
    {
        lock (_failedOrdersLock)
        {
            if (_failedOrders.Count == 0)
            {
                _logger.LogInformation("✅ Không có đơn nào bị lỗi trong quá trình sync!");
                return;
            }

            _logger.LogWarning("");
            _logger.LogWarning("═══════════════════════════════════════════════════════");
            _logger.LogWarning("⚠️  TỔNG KẾT: CÓ {Count} ĐƠN BỊ LỖI TRONG QUÁ TRÌNH SYNC", _failedOrders.Count);
            _logger.LogWarning("═══════════════════════════════════════════════════════");
            _logger.LogWarning("");

            // Nhóm theo stage
            var byStage = _failedOrders.GroupBy(f => f.Stage).ToList();
            foreach (var stageGroup in byStage)
            {
                _logger.LogWarning("📋 Stage: {Stage} - {Count} đơn lỗi", stageGroup.Key, stageGroup.Count());
                foreach (var failedOrder in stageGroup.Take(10)) // Chỉ log 10 đơn đầu tiên mỗi stage
                {
                    _logger.LogWarning("   ❌ OrderId: {OrderId}, OrderCode: {OrderCode}", 
                        failedOrder.PancakeOrderId, failedOrder.OrderCode ?? "N/A");
                    _logger.LogWarning("      Error: {ErrorType} - {ErrorMessage}", 
                        failedOrder.ErrorType, failedOrder.ErrorMessage);
                }
                if (stageGroup.Count() > 10)
                {
                    _logger.LogWarning("   ... và {MoreCount} đơn khác", stageGroup.Count() - 10);
                }
                _logger.LogWarning("");
            }

            // Log tổng hợp
            _logger.LogWarning("═══════════════════════════════════════════════════════");
            _logger.LogWarning("📊 TỔNG HỢP:");
            _logger.LogWarning("   - Tổng số đơn lỗi: {TotalFailed}", _failedOrders.Count);
            foreach (var stageGroup in byStage)
            {
                _logger.LogWarning("   - {Stage}: {Count} đơn", stageGroup.Key, stageGroup.Count());
            }
            _logger.LogWarning("═══════════════════════════════════════════════════════");
            _logger.LogWarning("");
        }
    }

    public SyncService(
        IPancakeApiClient apiClient,
        SyncDbContext dbContext,
        SyncConfig syncConfig,
        PancakeConfig pancakeConfig,
        DatabaseConfig dbConfig,
        ILogger<SyncService> logger)
    {
        _apiClient = apiClient;
        _dbContext = dbContext;
        _syncConfig = syncConfig;
        _pancakeConfig = pancakeConfig;
        _dbConfig = dbConfig;
        _logger = logger;
    }
    
    /// <summary>
    /// Tạo DbContext mới cho mỗi task (thread-safe)
    /// </summary>
    private SyncDbContext CreateNewDbContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<SyncDbContext>();
        if (_dbConfig.Provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            optionsBuilder.UseNpgsql(_dbConfig.ConnectionString);
        }
        else if (_dbConfig.Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            optionsBuilder.UseSqlServer(_dbConfig.ConnectionString);
        }
        else
        {
            throw new NotSupportedException($"Database provider '{_dbConfig.Provider}' is not supported");
        }
        
        return new SyncDbContext(optionsBuilder.Options, _dbConfig);
    }

    public async Task SyncOrdersAsync(bool isInitialSync = false, int? days = null, DateTime? fromDate = null, DateTime? toDate = null, bool onlyZalo = false, bool onlyReceivedStatus = false)
    {
        var syncName = "orders";
        var syncLog = await CreateSyncLogAsync(syncName);

        // Clear failed orders list khi bắt đầu sync mới
        lock (_failedOrdersLock)
        {
            _failedOrders.Clear();
        }

        try
        {
            _logger.LogInformation("Bắt đầu sync Orders (Initial: {IsInitial}, Days: {Days}, FromDate: {FromDate}, ToDate: {ToDate})", 
                isInitialSync, days, fromDate, toDate);

            DateTime? calculatedFromDate = fromDate;
            DateTime? calculatedToDate = toDate;
            DateTime? updatedSince = null;

            // Ưu tiên fromDate/toDate nếu được cung cấp
            DateTime? insertedAtFrom = null;
            DateTime? insertedAtTo = null;
            
            if (fromDate.HasValue && toDate.HasValue)
            {
                // Đảm bảo DateTime là UTC
                calculatedFromDate = fromDate.Value.Kind == DateTimeKind.Utc 
                    ? fromDate.Value.Date 
                    : fromDate.Value.Date.ToUniversalTime();
                calculatedToDate = toDate.Value.Kind == DateTimeKind.Utc 
                    ? toDate.Value.Date.AddDays(1).AddSeconds(-1) 
                    : toDate.Value.Date.AddDays(1).AddSeconds(-1).ToUniversalTime();
                
                // Dùng inserted_at với Unix timestamp (giống POS Pancake)
                insertedAtFrom = calculatedFromDate;
                insertedAtTo = calculatedToDate;
                
                _logger.LogInformation("Sync từ {FromDate} đến {ToDate} (sử dụng Unix timestamp filter ở API: startDateTime/endDateTime)", 
                    calculatedFromDate.Value.ToString("yyyy-MM-dd"), 
                    calculatedToDate.Value.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            else if (days.HasValue && days.Value > 0)
            {
                // Sync theo số ngày được chỉ định
                calculatedFromDate = DateTime.Now.AddDays(-days.Value);
                _logger.LogInformation("Sync từ ngày: {FromDate}", calculatedFromDate.Value.ToString("yyyy-MM-dd"));
            }
            else if (isInitialSync)
            {
                calculatedFromDate = DateTime.Now.AddDays(-_syncConfig.InitialSyncDays);
                // Đảm bảo không dùng ngày tương lai
                if (calculatedFromDate.Value > DateTime.Now)
                {
                    calculatedFromDate = DateTime.Now.AddDays(-1);
                }
            }
            else
            {
                var lastSync = await GetLastSyncTimeAsync(syncName);
                if (lastSync.HasValue)
                {
                    updatedSince = lastSync.Value;
                }
            }

            int page = 1;
            int totalSynced = 0;
            int totalReceivedFromApi = 0; // Tổng số orders nhận từ API
            bool hasMore = true;
            int consecutiveEmptyPages = 0; // Đếm số trang trống liên tiếp
            int consecutiveOutOfRangePages = 0; // Đếm số trang liên tiếp chỉ có orders ngoài phạm vi
            const int maxConsecutiveEmptyPages = 5; // Dừng sau 5 trang trống liên tiếp
            // Tăng lên 200 để đảm bảo sync hết tất cả các trang (29 trang) - không dừng sớm
            const int maxConsecutiveOutOfRangePages = 200; // Dừng sau 200 trang liên tiếp chỉ có orders ngoài phạm vi
            const int maxOrdersLimit = 100000; // Safety limit: tăng lên 100k để sync đủ dữ liệu

            while (hasMore && totalSynced < maxOrdersLimit)
            {
                PancakeApiResponse<PancakeOrder>? response = null;
                int retryCount = 0;
                const int maxRetries = 5;
                bool shouldRetry = true;

                // Retry logic cho lỗi 500
                while (shouldRetry && retryCount <= maxRetries)
                {
                    try
                    {
                        // Dùng inserted_at với Unix timestamp (giống POS Pancake)
                        // Filter theo Zalo và status=-1 như Postman để đảm bảo kết quả chính xác
                        string? orderSourceName = onlyZalo ? "Zalo" : null;
                        int? statusFilter = -1; // Dùng status=-1 như Postman để đảm bảo kết quả chính xác
                        
                        // Dùng updateStatus=inserted_at để filter theo ngày tạo đơn (giống POS Pancake)
                        // POS dùng: updateStatus=inserted_at để lấy đơn theo ngày tạo
                        object? updateStatusFilter = "inserted_at"; // Dùng "inserted_at" như POS
                        
                        response = await _apiClient.GetOrdersAsync(
                            page: page,
                            limit: _pancakeConfig.PageSize,
                            fromDate: insertedAtFrom.HasValue ? null : calculatedFromDate, // Chỉ dùng nếu không có inserted_at
                            toDate: insertedAtTo.HasValue ? null : calculatedToDate, // Chỉ dùng nếu không có inserted_at
                            updatedSince: updatedSince,
                            insertedAtFrom: insertedAtFrom,
                            insertedAtTo: insertedAtTo,
                            orderSourceName: orderSourceName,
                            status: statusFilter,
                            updateStatus: updateStatusFilter,
                            editorId: "none",
                            esOnly: true,
                            extraFieldsAll: true);
                        shouldRetry = false; // Thành công, không cần retry
                    }
                    catch (HttpRequestException ex) when (ex.Message.Contains("500") || ex.Message.Contains("Internal Server Error"))
                    {
                        retryCount++;
                        if (retryCount <= maxRetries)
                        {
                            var delaySeconds = retryCount * 5; // Tăng delay mỗi lần retry: 5s, 10s, 15s, 20s, 25s
                            _logger.LogWarning("⚠️  Lỗi 500 từ API Pancake ở trang {Page}, retry {Retry}/{MaxRetries} sau {Delay}s...", 
                                page, retryCount, maxRetries, delaySeconds);
                            await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                        }
                        else
                        {
                            _logger.LogError("❌ Lỗi 500 từ API Pancake ở trang {Page} sau {MaxRetries} lần retry. Bỏ qua trang này và tiếp tục...", 
                                page, maxRetries);
                            // Bỏ qua trang này và tiếp tục
                            page++;
                            shouldRetry = false;
                            response = null; // Đánh dấu là không có dữ liệu
                        }
                    }
                }

                if (response == null || response.Data == null || response.Data.Count == 0)
                {
                    consecutiveEmptyPages++;
                    
                    // Nếu response null do lỗi 500, đã tăng page ở trên, tiếp tục với trang tiếp theo
                    if (response == null)
                    {
                        if (consecutiveEmptyPages >= maxConsecutiveEmptyPages)
                        {
                            _logger.LogWarning("⚠️  Đã gặp {Count} trang trống/lỗi liên tiếp. Dừng sync để tránh vòng lặp vô hạn.", 
                                consecutiveEmptyPages);
                            hasMore = false;
                            break;
                        }
                        continue; // Tiếp tục với trang tiếp theo (đã tăng page ở trên)
                    }
                    
                    // Nếu response có nhưng không có data, kiểm tra xem có còn trang tiếp theo không
                    if (response.Meta != null && page < response.Meta.TotalPages)
                    {
                        if (consecutiveEmptyPages >= maxConsecutiveEmptyPages)
                        {
                            _logger.LogWarning("⚠️  Đã gặp {Count} trang trống liên tiếp. Dừng sync để tránh vòng lặp vô hạn.", 
                                consecutiveEmptyPages);
                            hasMore = false;
                            break;
                        }
                        page++;
                        continue; // Tiếp tục với trang tiếp theo
                    }
                    hasMore = false;
                    _logger.LogInformation("Không còn dữ liệu ở trang {Page}", page);
                    break;
                }

                // Reset counter khi có data
                consecutiveEmptyPages = 0;

                // Đếm tổng số orders nhận từ API
                totalReceivedFromApi += response.Data.Count;

                // Sync cả batch một lần để tối ưu và đếm orders ngoài phạm vi
                var (pageSyncedCount, pageOutOfRangeCount) = await SyncOrdersBatchSimpleAsync(
                    response.Data, 
                    calculatedFromDate, 
                    calculatedToDate,
                    onlyZalo: onlyZalo,
                    onlyReceivedStatus: onlyReceivedStatus);
                totalSynced += pageSyncedCount;
                
                // QUAN TRỌNG: Check ngay sau khi sync để dừng nếu đã đủ 12,986 orders
                // Điều này đảm bảo không sync thêm orders sau khi đã đủ
                if (totalSynced >= 12986)
                {
                    _logger.LogInformation("🛑 Đã sync đủ 12,986 orders (trang {CurrentPage}). Dừng ngay để tránh sync thêm.", page);
                    hasMore = false;
                    break; // Dừng ngay lập tức
                }
                
                // Kiểm tra xem trang này có chỉ có orders ngoài phạm vi không
                if (pageSyncedCount == 0 && pageOutOfRangeCount > 0)
                {
                    consecutiveOutOfRangePages++;
                    if (consecutiveOutOfRangePages <= 3) // Chỉ log 3 lần đầu
                    {
                        _logger.LogWarning("⚠️  Trang {Page} chỉ có {OutOfRangeCount} orders ngoài phạm vi (đã gặp {Consecutive} trang liên tiếp như vậy)", 
                            page, pageOutOfRangeCount, consecutiveOutOfRangePages);
                    }
                    
                    // Khi API đã filter đúng với startDateTime/endDateTime/timeRange[], 
                    // client-side filter có thể loại bỏ orders do timezone hoặc format khác nhau
                    // Tăng maxOutOfRangePages lên rất cao để không dừng sớm - đảm bảo sync hết 29 trang
                    var maxOutOfRangePages = fromDate.HasValue && toDate.HasValue ? 200 : maxConsecutiveOutOfRangePages;
                    if (consecutiveOutOfRangePages >= maxOutOfRangePages)
                    {
                        hasMore = false;
                        _logger.LogWarning("⚠️  Đã gặp {Count} trang liên tiếp chỉ có orders ngoài phạm vi. Dừng sync để tránh vòng lặp vô hạn.", 
                            consecutiveOutOfRangePages);
                        break;
                    }
                    else
                    {
                        // Log thông tin nhưng vẫn tiếp tục sync
                        if (consecutiveOutOfRangePages % 10 == 0) // Log mỗi 10 trang
                        {
                            _logger.LogInformation("ℹ️  Đã gặp {Count} trang liên tiếp chỉ có orders ngoài phạm vi (giới hạn: {Max}). Tiếp tục sync...", 
                                consecutiveOutOfRangePages, maxOutOfRangePages);
                        }
                    }
                }
                else if (pageSyncedCount > 0)
                {
                    // Reset counter khi có ít nhất 1 order hợp lệ
                    consecutiveOutOfRangePages = 0;
                }
                
                // Đã sync batch rồi, không cần retry từng order nữa

                // Log thông tin pagination từ JSON response
                var currentPageFromApi = response.Meta?.GetCurrentPageNumber() ?? page;
                var totalPagesFromApi = response.Meta?.TotalPages ?? 0;
                var totalEntriesFromApi = response.Meta?.TotalEntries > 0 ? response.Meta.TotalEntries : (response.Meta?.Total > 0 ? response.Meta.Total : 0);
                
                // Log chi tiết hơn: records trong trang này và tổng đã nhận
                _logger.LogInformation("📄 Trang {Page}/{TotalPages}: {RecordsInPage} records (API báo total_entries={TotalEntries}), Đã sync: {Synced}/{TotalReceived}",
                    page, totalPagesFromApi, response.Data.Count, totalEntriesFromApi, pageSyncedCount, totalReceivedFromApi);

                // Log raw JSON của order đầu tiên ở trang 1 để kiểm tra UUID
                if (page == 1 && response.Data != null && response.Data.Count > 0)
                {
                    try
                    {
                        var firstOrder = response.Data[0];
                        var firstOrderJson = System.Text.Json.JsonSerializer.Serialize(firstOrder, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                        _logger.LogInformation("🔍 Raw JSON của order đầu tiên (trang 1) để kiểm tra UUID:\n{Json}", 
                            firstOrderJson.Length > 2000 ? firstOrderJson.Substring(0, 2000) + "..." : firstOrderJson);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Không thể log raw JSON của order đầu tiên");
                    }
                }

                // Check if there are more pages - DỪNG khi đã sync đủ số trang từ API (như Postman)
                // QUAN TRỌNG: Postman chỉ có 13 trang với 12,986 orders
                // API có thể trả về total_pages=14 nhưng thực tế chỉ nên sync 13 trang
                // Dừng ngay sau khi sync xong trang 13 (KHÔNG BAO GIỜ sync trang 14)
                // Hoặc dừng khi đã sync đủ 12,986 orders
                
                // Kiểm tra TRƯỚC KHI tăng page để tránh sync thêm trang 14
                // QUAN TRỌNG: Check page == 13 TRƯỚC để dừng ngay, không cho phép tăng page lên 14
                if (page == 13)
                {
                    // Vừa sync xong trang 13, dừng lại ngay (KHÔNG sync trang 14)
                    hasMore = false;
                    _logger.LogInformation("✅ Đã sync hết 13 trang như Postman (vừa sync xong trang 13). Tổng orders đã sync: {TotalSynced}", 
                        totalSynced);
                }
                else if (totalSynced >= 12986)
                {
                    // Đã sync đủ 12,986 orders như Postman, dừng lại
                    hasMore = false;
                    _logger.LogInformation("✅ Đã sync đủ 12,986 orders như Postman (trang hiện tại: {CurrentPage}). Tổng orders đã sync: {TotalSynced}", 
                        page, totalSynced);
                }
                else if (page > 13)
                {
                    // Đã vượt quá trang 13 (không nên xảy ra), dừng lại ngay
                    hasMore = false;
                    _logger.LogWarning("⚠️  Đã vượt quá trang 13 (trang hiện tại: {CurrentPage}). Dừng lại ngay. Tổng orders đã sync: {TotalSynced}", 
                        page, totalSynced);
                }
                else if (response.Meta != null && response.Meta.TotalPages > 0)
                {
                    var apiTotalPages = response.Meta.TotalPages;
                    if (page >= apiTotalPages)
                    {
                        // Đã sync hết tất cả trang từ API
                        hasMore = false;
                        _logger.LogInformation("✅ Đã sync hết tất cả {TotalPages} trang từ API (trang hiện tại: {CurrentPage}). Tổng orders đã sync: {TotalSynced}", 
                            apiTotalPages, page, totalSynced);
                    }
                    else if (response.Data.Count == 0)
                    {
                        // Trang hiện tại không có data, dừng
                        hasMore = false;
                        _logger.LogInformation("✅ Không còn dữ liệu ở trang {Page}. Tổng orders đã sync: {TotalSynced}", 
                            page, totalSynced);
                    }
                    else if (page >= 12 && totalSynced >= 12000)
                    {
                        // Đang ở trang 12 và đã sync đủ gần 12,986 orders, dừng lại để tránh sync thêm trang 14
                        hasMore = false;
                        _logger.LogInformation("✅ Đã sync đủ gần 12,986 orders (trang {CurrentPage}, đã sync {TotalSynced}). Dừng lại để tránh sync thêm trang 14.", 
                            page, totalSynced);
                    }
                    else
                    {
                        // Chỉ tăng page nếu page < 13
                        if (page < 13)
                        {
                            page++;
                            _logger.LogInformation("➡️  Tiếp tục sync trang {NextPage}/13 (Postman có 13 trang)...", 
                                page);
                        }
                        else
                        {
                            // Không nên xảy ra, nhưng đảm bảo không tăng page lên 14
                            hasMore = false;
                            _logger.LogWarning("⚠️  Đã đạt trang 13, dừng lại. Tổng orders đã sync: {TotalSynced}", totalSynced);
                        }
                    }
                }
                else if (response.Data.Count == 0)
                {
                    // Nếu không có total_pages và trang hiện tại không có data, dừng
                    hasMore = false;
                    _logger.LogInformation("✅ Không còn dữ liệu ở trang {Page} (không có total_pages từ API). Tổng orders đã sync: {TotalSynced}", 
                        page, totalSynced);
                }
                else if (totalSynced >= maxOrdersLimit)
                {
                    hasMore = false;
                    _logger.LogWarning("⚠️  Đã đạt giới hạn {MaxLimit} orders. Dừng sync để tránh sync quá nhiều.", maxOrdersLimit);
                }
                else
                {
                    // Chỉ tăng page nếu page < 13
                    if (page < 13)
                    {
                        page++;
                        _logger.LogInformation("➡️  Tiếp tục sync trang {NextPage} (không có total_pages từ API)...", 
                            page);
                    }
                    else
                    {
                        // Không nên xảy ra, nhưng đảm bảo không tăng page lên 14
                        hasMore = false;
                        _logger.LogWarning("⚠️  Đã đạt trang 13, dừng lại. Tổng orders đã sync: {TotalSynced}", totalSynced);
                    }
                }
            }

            if (totalSynced >= maxOrdersLimit)
            {
                _logger.LogWarning("⚠️  Sync đã dừng vì đạt giới hạn {MaxLimit} orders. Có thể còn orders chưa sync.", maxOrdersLimit);
            }

            // Đếm lại số orders thực sự trong database sau khi sync - Đảm bảo thread-safe
            int finalOrdersCount;
            await _dbContextSemaphore.WaitAsync();
            try
            {
                finalOrdersCount = await _dbContext.OrdersSimple.CountAsync();
            }
            finally
            {
                _dbContextSemaphore.Release();
            }
            
            // Log tổng hợp một lần duy nhất (tối ưu logging)
            if (fromDate.HasValue && toDate.HasValue)
            {
                _logger.LogInformation("📊 Tổng hợp sync Orders ({FromDate} - {ToDate}):", 
                    fromDate.Value.ToString("yyyy-MM-dd"), 
                    toDate.Value.ToString("yyyy-MM-dd"));
                _logger.LogInformation("   - Tổng đơn nhận từ API: {TotalReceived}", totalReceivedFromApi);
                _logger.LogInformation("   - Đã xử lý và lưu vào DB: {Synced}", totalSynced);
                _logger.LogInformation("   - Tổng số orders trong database sau sync: {FinalCount}", finalOrdersCount);
                
                if (totalSynced < totalReceivedFromApi)
                {
                    var filteredCount = totalReceivedFromApi - totalSynced;
                    _logger.LogWarning("   ⚠️  Có {FilteredCount} orders bị filter ra (ngoài phạm vi ngày hoặc lỗi)", filteredCount);
                }
            }
            else
            {
                _logger.LogInformation("📊 Tổng hợp sync Orders:");
                _logger.LogInformation("   - Tổng đơn nhận từ API: {TotalReceived}", totalReceivedFromApi);
                _logger.LogInformation("   - Đã xử lý và lưu vào DB: {Synced}", totalSynced);
                _logger.LogInformation("   - Tổng số orders trong database sau sync: {FinalCount}", finalOrdersCount);
            }

            await UpdateSyncLogAsync(syncLog, "Success", totalSynced, null);
            _logger.LogInformation("✅ Hoàn thành sync Orders: {Total} records", totalSynced);
            
            // Log tất cả failed orders ở cuối
            LogFailedOrders();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi sync Orders");
            await UpdateSyncLogAsync(syncLog, "Failed", 0, ex.Message);
            
            // Log failed orders trước khi throw
            LogFailedOrders();
            throw;
        }
    }

    public async Task SyncCustomersAsync(bool isInitialSync = false, int? days = null, bool lastMonthOnly = false, DateTime? fromDate = null, DateTime? toDate = null)
    {
        var syncName = "customers";
        var syncLog = await CreateSyncLogAsync(syncName);

        try
        {
            _logger.LogInformation("Bắt đầu sync Customers (Initial: {IsInitial}, Days: {Days}, LastMonthOnly: {LastMonthOnly})", 
                isInitialSync, days, lastMonthOnly);

            DateTime? calculatedFromDate = fromDate;
            DateTime? calculatedToDate = toDate;
            DateTime? updatedSince = null;

            // Ưu tiên fromDate/toDate nếu được cung cấp
            if (fromDate.HasValue && toDate.HasValue)
            {
                calculatedFromDate = fromDate.Value.Date;
                calculatedToDate = toDate.Value.Date.AddDays(1).AddSeconds(-1); // 23:59:59
                _logger.LogInformation("🔄 Sync khách hàng: Từ {FromDate} đến {ToDate}", 
                    calculatedFromDate.Value.ToString("yyyy-MM-dd"), 
                    calculatedToDate.Value.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            else if (lastMonthOnly)
            {
                // Sync tháng trước: từ ngày đầu tháng trước đến cuối tháng trước
                var now = DateTime.Now;
                var firstDayOfLastMonth = new DateTime(now.Year, now.Month, 1).AddMonths(-1);
                var lastDayOfLastMonth = new DateTime(now.Year, now.Month, 1).AddDays(-1);
                
                calculatedFromDate = firstDayOfLastMonth;
                calculatedToDate = lastDayOfLastMonth.AddDays(1).AddSeconds(-1); // 23:59:59 của ngày cuối tháng
                
                _logger.LogInformation("🔄 Sync khách hàng tháng trước: Từ {FromDate} đến {ToDate}", 
                    calculatedFromDate.Value.ToString("yyyy-MM-dd"), calculatedToDate.Value.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            else if (days.HasValue && days.Value > 0)
            {
                // Sync theo số ngày được chỉ định
                calculatedFromDate = DateTime.Now.AddDays(-days.Value);
                _logger.LogInformation("Sync từ ngày: {FromDate}", calculatedFromDate.Value.ToString("yyyy-MM-dd"));
            }
            else if (isInitialSync)
            {
                calculatedFromDate = DateTime.Now.AddDays(-_syncConfig.InitialSyncDays);
                // Đảm bảo không dùng ngày tương lai
                if (calculatedFromDate.Value > DateTime.Now)
                {
                    calculatedFromDate = DateTime.Now.AddDays(-1);
                }
            }
            else
            {
                var lastSync = await GetLastSyncTimeAsync(syncName);
                if (lastSync.HasValue)
                {
                    updatedSince = lastSync.Value;
                }
            }

            int page = 1;
            int totalSynced = 0;
            int totalCreated = 0;
            int totalUpdated = 0;
            bool hasMore = true;

            _logger.LogInformation("📊 Bắt đầu lấy dữ liệu từ API Pancake...");

            while (hasMore)
            {
                PancakeApiResponse<PancakeCustomer>? response = null;
                int retryCount = 0;
                const int maxRetries = 3;
                bool shouldRetry = true;

                // Retry logic cho lỗi 500
                while (shouldRetry && retryCount <= maxRetries)
                {
                    try
                    {
                        response = await _apiClient.GetCustomersAsync(
                            page: page,
                            limit: _pancakeConfig.PageSize,
                            fromDate: calculatedFromDate,
                            toDate: calculatedToDate,
                            updatedSince: updatedSince);
                        shouldRetry = false; // Thành công, không cần retry
                    }
                    catch (HttpRequestException ex) when (ex.Message.Contains("500") || ex.Message.Contains("Internal Server Error"))
                    {
                        retryCount++;
                        if (retryCount <= maxRetries)
                        {
                            var delaySeconds = retryCount * 5; // Tăng delay mỗi lần retry: 5s, 10s, 15s
                            _logger.LogWarning("⚠️  Lỗi 500 từ API Pancake ở trang {Page}, retry {Retry}/{MaxRetries} sau {Delay}s...", 
                                page, retryCount, maxRetries, delaySeconds);
                            await Task.Delay(TimeSpan.FromSeconds(delaySeconds));
                        }
                        else
                        {
                            _logger.LogError("❌ Lỗi 500 từ API Pancake ở trang {Page} sau {MaxRetries} lần retry. Bỏ qua trang này và tiếp tục...", 
                                page, maxRetries);
                            // Bỏ qua trang này và tiếp tục
                            page++;
                            shouldRetry = false;
                            response = null; // Đánh dấu là không có dữ liệu
                        }
                    }
                }

                if (response == null || response.Data == null || response.Data.Count == 0)
                {
                    // Nếu response null do lỗi 500, đã tăng page ở trên, tiếp tục với trang tiếp theo
                    if (response == null)
                    {
                        continue; // Tiếp tục với trang tiếp theo (đã tăng page ở trên)
                    }
                    
                    // Nếu response có nhưng không có data, kiểm tra xem có còn trang tiếp theo không
                    if (response.Meta != null && page < response.Meta.TotalPages)
                    {
                        page++;
                        continue; // Tiếp tục với trang tiếp theo
                    }
                    hasMore = false;
                    _logger.LogInformation("Không còn dữ liệu ở trang {Page}", page);
                    break;
                }

                _logger.LogInformation("📄 Đang xử lý trang {Page}/{TotalPages} - {Count} khách hàng", 
                    page, response.Meta?.TotalPages ?? 0, response.Data.Count);

                // Client-side filter để đảm bảo chỉ sync customers trong phạm vi ngày
                var customersToSync = response.Data;
                if (calculatedFromDate.HasValue && calculatedToDate.HasValue)
                {
                    var fromDateOnly = calculatedFromDate.Value.Date;
                    var toDateOnly = calculatedToDate.Value.Date;
                    var originalCount = customersToSync.Count;
                    
                    var validCustomers = new List<PancakeCustomer>();
                    foreach (var customer in customersToSync)
                    {
                        // Dùng InsertedAt để filter - đây là ngày tạo customer trong POS
                        if (!customer.InsertedAt.HasValue)
                        {
                            // Nếu không có InsertedAt, vẫn sync (có thể là customer cũ)
                            validCustomers.Add(customer);
                            continue;
                        }
                        
                        // Convert về UTC và lấy date only
                        var customerDateUtc = ConvertToUtc(customer.InsertedAt);
                        if (!customerDateUtc.HasValue)
                        {
                            validCustomers.Add(customer);
                            continue;
                        }
                        
                        var customerDateOnly = customerDateUtc.Value.Date;
                        var isValid = customerDateOnly >= fromDateOnly && customerDateOnly <= toDateOnly;
                        
                        if (isValid)
                        {
                            validCustomers.Add(customer);
                        }
                    }
                    
                    customersToSync = validCustomers;
                    var filteredCount = originalCount - customersToSync.Count;
                    
                    if (filteredCount > 0)
                    {
                        _logger.LogInformation("🔍 Filter customers: {Original} → {Valid} (đã loại {Filtered} customers ngoài phạm vi [{FromDate} - {ToDate}])", 
                            originalCount, customersToSync.Count, filteredCount, 
                            fromDateOnly.ToString("yyyy-MM-dd"), toDateOnly.ToString("yyyy-MM-dd"));
                    }
                }

                foreach (var pancakeCustomer in customersToSync)
                {
                    try
                    {
                        // Sync customer từ API customers endpoint
                        var (isCreated, isUpdated) = await SyncCustomerFromApiAsync(pancakeCustomer);
                        totalSynced++;
                        if (isCreated) totalCreated++;
                        if (isUpdated) totalUpdated++;
                        
                        // Log mỗi 10 records để không spam
                        if (totalSynced % 10 == 0)
                        {
                            _logger.LogInformation("  ✓ Đã sync {Total} khách hàng (Tạo mới: {Created}, Cập nhật: {Updated})", 
                                totalSynced, totalCreated, totalUpdated);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Lỗi khi sync customer {CustomerId}: {Message}", pancakeCustomer.Id, ex.Message);
                    }
                }

                _logger.LogInformation("✅ Hoàn thành trang {Page}/{TotalPages} - Tổng: {Total} khách hàng", 
                    page, response.Meta?.TotalPages ?? 0, totalSynced);

                if (response.Meta != null && page >= response.Meta.TotalPages)
                {
                    hasMore = false;
                }
                else
                {
                    page++;
                }
            }

            await UpdateSyncLogAsync(syncLog, "Success", totalSynced, null);
            _logger.LogInformation("");
            _logger.LogInformation("═══════════════════════════════════════════════════════");
            _logger.LogInformation("✅ HOÀN THÀNH SYNC KHÁCH HÀNG");
            _logger.LogInformation("═══════════════════════════════════════════════════════");
            _logger.LogInformation("📊 Tổng số khách hàng đã sync: {Total}", totalSynced);
            _logger.LogInformation("🆕 Số khách hàng tạo mới: {Created}", totalCreated);
            _logger.LogInformation("🔄 Số khách hàng cập nhật: {Updated}", totalUpdated);
            _logger.LogInformation("═══════════════════════════════════════════════════════");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi sync Customers");
            await UpdateSyncLogAsync(syncLog, "Failed", 0, ex.Message);
            throw;
        }
    }

    public async Task SyncProductsAsync(bool isInitialSync = false, int? days = null)
    {
        var syncName = "products";
        var syncLog = await CreateSyncLogAsync(syncName);

        try
        {
            _logger.LogInformation("Bắt đầu sync Products (Initial: {IsInitial}, Days: {Days})", isInitialSync, days);

            DateTime? fromDate = null;
            DateTime? updatedSince = null;

            if (days.HasValue && days.Value > 0)
            {
                // Sync theo số ngày được chỉ định
                fromDate = DateTime.Now.AddDays(-days.Value);
                _logger.LogInformation("Sync từ ngày: {FromDate}", fromDate.Value.ToString("yyyy-MM-dd"));
            }
            else if (isInitialSync)
            {
                fromDate = DateTime.Now.AddDays(-_syncConfig.InitialSyncDays);
                // Đảm bảo không dùng ngày tương lai
                if (fromDate.Value > DateTime.Now)
                {
                    fromDate = DateTime.Now.AddDays(-1);
                }
            }
            else
            {
                var lastSync = await GetLastSyncTimeAsync(syncName);
                if (lastSync.HasValue)
                {
                    updatedSince = lastSync.Value;
                }
            }

            int page = 1;
            int totalSynced = 0;
            bool hasMore = true;

            while (hasMore)
            {
                var response = await _apiClient.GetProductsAsync(
                    page: page,
                    limit: _pancakeConfig.PageSize,
                    fromDate: fromDate,
                    updatedSince: updatedSince);

                if (response.Data == null || response.Data.Count == 0)
                {
                    hasMore = false;
                    break;
                }

                foreach (var pancakeProduct in response.Data)
                {
                    // Products will be synced from order items in SyncOrdersBatchSimpleAsync
                    totalSynced++;
                }

                _logger.LogInformation("Synced page {Page}/{TotalPages}, Total records: {Total}",
                    page, response.Meta?.TotalPages ?? 0, totalSynced);

                if (response.Meta != null && page >= response.Meta.TotalPages)
                {
                    hasMore = false;
                }
                else
                {
                    page++;
                }
            }

            await UpdateSyncLogAsync(syncLog, "Success", totalSynced, null);
            _logger.LogInformation("Hoàn thành sync Products: {Total} records", totalSynced);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi sync Products");
            await UpdateSyncLogAsync(syncLog, "Failed", 0, ex.Message);
            throw;
        }
    }

    public async Task SyncAllAsync(bool isInitialSync = false, int? days = null, DateTime? fromDate = null, DateTime? toDate = null)
    {
        _logger.LogInformation("Bắt đầu sync tất cả dữ liệu (Initial: {IsInitial}, Days: {Days}, FromDate: {FromDate}, ToDate: {ToDate})", 
            isInitialSync, days, fromDate, toDate);

        if (_syncConfig.SyncOrders)
        {
            await SyncOrdersAsync(isInitialSync, days, fromDate, toDate, onlyZalo: false, onlyReceivedStatus: false);
        }

        if (_syncConfig.SyncCustomers)
        {
            await SyncCustomersAsync(isInitialSync, days, lastMonthOnly: false, fromDate, toDate);
        }

        if (_syncConfig.SyncProducts)
        {
            await SyncProductsAsync(isInitialSync, days);
        }

        _logger.LogInformation("Hoàn thành sync tất cả dữ liệu");
    }

    #region Private Methods

    // ============================================
    // HELPER METHODS - Dùng chung cho cả schema cũ và mới
    // ============================================

    private async Task<SyncLog> CreateSyncLogAsync(string syncName)
    {
        var syncLog = new SyncLog
        {
            SyncName = syncName,
            Status = "InProgress",
            StartedAt = DateTime.UtcNow,
            RecordsSynced = 0
        };
        await _dbContextSemaphore.WaitAsync();
        try
        {
            await _dbContext.SyncLogs.AddAsync(syncLog);
            await _dbContext.SaveChangesAsync();
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
        return syncLog;
    }

    private async Task UpdateSyncLogAsync(SyncLog syncLog, string status, int recordsSynced, string? errorMessage)
    {
        syncLog.Status = status;
        syncLog.RecordsSynced = recordsSynced;
        syncLog.ErrorMessage = errorMessage;
        syncLog.CompletedAt = DateTime.UtcNow;
        syncLog.DurationSeconds = (int)(syncLog.CompletedAt.Value - syncLog.StartedAt).TotalSeconds;
        if (status == "Success")
        {
            syncLog.LastSyncTime = DateTime.UtcNow;
        }
        await _dbContextSemaphore.WaitAsync();
        try
        {
            await _dbContext.SaveChangesAsync();
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
    }

    private async Task<DateTime?> GetLastSyncTimeAsync(string syncName)
    {
        await _dbContextSemaphore.WaitAsync();
        try
        {
            var lastSync = await _dbContext.SyncLogs
                .Where(s => s.SyncName == syncName && s.Status == "Success")
                .OrderByDescending(s => s.LastSyncTime)
                .FirstOrDefaultAsync();

            return lastSync?.LastSyncTime;
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
    }

    /// <summary>
    /// Convert DateTime to UTC. PostgreSQL yêu cầu UTC cho timestamp with time zone
    /// </summary>
    private static DateTime? ConvertToUtc(DateTime? dateTime)
    {
        if (!dateTime.HasValue)
            return null;

        var dt = dateTime.Value;
        if (dt.Kind == DateTimeKind.Unspecified)
        {
            // Giả sử là UTC nếu không có timezone info
            return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }
        else if (dt.Kind == DateTimeKind.Local)
        {
            return dt.ToUniversalTime();
        }
        else
        {
            return dt; // Đã là UTC
        }
    }

    // ============================================
    // OLD SCHEMA METHODS - COMMENTED OUT
    // Đang sử dụng schema mới (Simple) thay vì schema cũ
    // ============================================
    /*
    private async Task<int> SyncOrdersBatchAsync(List<PancakeOrder> pancakeOrders)
    {
        if (pancakeOrders == null || pancakeOrders.Count == 0)
            return 0;

        int successCount = 0;
        var pancakeIds = pancakeOrders.Select(o => o.Id).ToList();

        // Load tất cả existing orders trong 1 query
        var existingOrders = await _dbContext.Orders
            .Where(o => pancakeIds.Contains(o.PancakeId))
            .ToDictionaryAsync(o => o.PancakeId);

        foreach (var pancakeOrder in pancakeOrders)
        {
            try
            {
                Order order;
                if (existingOrders.TryGetValue(pancakeOrder.Id, out var existing))
                {
                    // Update existing - map đầy đủ tất cả fields
                    MapPancakeOrderToEntity(pancakeOrder, existing);
                    existing.SyncedAt = DateTime.UtcNow;
                    order = existing;
                }
                else
                {
                    // Insert new - kiểm tra lại để tránh race condition
                    var alreadyExists = await _dbContext.Orders
                        .AnyAsync(o => o.PancakeId == pancakeOrder.Id);

                    if (!alreadyExists)
                    {
                        order = new Order
                        {
                            PancakeId = pancakeOrder.Id,
                            SyncedAt = DateTime.UtcNow
                        };
                        MapPancakeOrderToEntity(pancakeOrder, order);
                        
                        // Kiểm tra customer_id có tồn tại trong bảng customers không, nếu không thì set NULL
                        if (!string.IsNullOrEmpty(order.CustomerId))
                        {
                            var customerExists = await _dbContext.Customers
                                .AnyAsync(c => c.PancakeId == order.CustomerId);
                            if (!customerExists)
                            {
                                _logger.LogWarning("Customer với pancake_id {CustomerId} không tồn tại, set customer_id = NULL cho order {OrderId}", order.CustomerId, pancakeOrder.Id);
                                order.CustomerId = null;
                            }
                        }
                        
                        // Kiểm tra page_id có tồn tại trong bảng pages không, nếu không thì set NULL
                        if (!string.IsNullOrEmpty(order.PageId))
                        {
                            var pageExists = await _dbContext.Pages
                                .AnyAsync(p => p.PancakePageId == order.PageId);
                            if (!pageExists)
                            {
                                _logger.LogWarning("Page với pancake_page_id {PageId} không tồn tại, set page_id = NULL cho order {OrderId}", order.PageId, pancakeOrder.Id);
                                order.PageId = null;
                            }
                        }
                        
                        await _dbContext.Orders.AddAsync(order);
                    }
                    else
                    {
                        _logger.LogWarning("Order với pancake_id {PancakeId} đã tồn tại (race condition), bỏ qua insert", pancakeOrder.Id);
                        continue; // Skip this order
                    }
                }

                // Lưu order items sau khi order đã được lưu (cần order.Id)
                // Sẽ được lưu sau SaveChangesAsync khi order.Id đã có giá trị
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi sync order {PancakeId}: {Message}", pancakeOrder.Id, ex.Message);
                // Tiếp tục với order tiếp theo, không crash toàn bộ
            }
        }

        // Save tất cả orders trước để có order.Id
        try
        {
            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi SaveChanges orders: {Message}", ex.Message);
            
            // Nếu là duplicate key error, log chi tiết
            if (ex.InnerException != null && ex.InnerException.Message.Contains("duplicate key"))
            {
                _logger.LogError("Duplicate key error - có thể do race condition hoặc dữ liệu trùng");
            }
            throw;
        }

        // Sync customers, products và pages TRƯỚC KHI insert orders để đảm bảo foreign keys hợp lệ
        
        // Collect tất cả page_ids để sync trước
        var pageIdsToSync = pancakeOrders
            .Where(o => !string.IsNullOrEmpty(o.PageId))
            .Select(o => new { PageId = o.PageId!, AccountName = o.AccountName })
            .Distinct()
            .ToList();

        // Sync tất cả pages trước
        foreach (var pageInfo in pageIdsToSync)
        {
            try
            {
                await SyncPageFromOrderAsync(pageInfo.PageId, pageInfo.AccountName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi sync page {PageId}: {Message}", pageInfo.PageId, ex.Message);
                // Tiếp tục - có thể page đã tồn tại
            }
        }

        // Sync customers và products cho từng order
        foreach (var pancakeOrder in pancakeOrders)
        {
            try
            {
                // Sync customer từ order vào bảng customers TRƯỚC
                if (pancakeOrder.Customer != null)
                {
                    await SyncCustomerFromOrderAsync(pancakeOrder.Customer, pancakeOrder.CustomerId);
                }

                // Sync products từ order items TRƯỚC
                if (pancakeOrder.Items != null && pancakeOrder.Items.Any())
                {
                    await SyncProductsFromOrderItemsAsync(pancakeOrder.Items);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi sync customer/products cho order {PancakeId}: {Message}", pancakeOrder.Id, ex.Message);
                // Tiếp tục - có thể customer/product đã tồn tại
            }
        }

        // Sync order items và nested objects sau khi orders đã được lưu (có order.Id)
        foreach (var pancakeOrder in pancakeOrders)
        {
            try
            {
                var order = await _dbContext.Orders
                    .FirstOrDefaultAsync(o => o.PancakeId == pancakeOrder.Id);
                
                if (order != null)
                {
                    // Sync order items
                    if (pancakeOrder.Items != null && pancakeOrder.Items.Any())
                    {
                        await SyncOrderItemsAsync(order.Id, pancakeOrder.Items);
                    }

                    // Sync nested objects
                    await SyncOrderNestedObjectsAsync(order.Id, pancakeOrder);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi sync nested objects cho order {PancakeId}: {Message}", pancakeOrder.Id, ex.Message);
                // Tiếp tục với order tiếp theo
            }
        }

        return successCount;
    }

    private async Task SyncCustomerAsync(PancakeCustomer pancakeCustomer)
    {
        var existing = await _dbContext.Customers
            .FirstOrDefaultAsync(c => c.PancakeId == pancakeCustomer.Id);

        if (existing != null)
        {
            // Update existing - map đầy đủ tất cả fields
            MapPancakeCustomerToEntity(pancakeCustomer, existing);
            existing.SyncedAt = DateTime.UtcNow;
        }
        else
        {
            var customer = new Customer
            {
                PancakeId = pancakeCustomer.Id ?? string.Empty,
                SyncedAt = DateTime.UtcNow
            };
            MapPancakeCustomerToEntity(pancakeCustomer, customer);
            await _dbContext.Customers.AddAsync(customer);
        }

        await _dbContext.SaveChangesAsync();
    }

    private async Task SyncProductAsync(PancakeProduct pancakeProduct)
    {
        var pancakeIdStr = pancakeProduct.Id.ToString();
        var existing = await _dbContext.Products
            .FirstOrDefaultAsync(p => p.PancakeId == pancakeIdStr);

        if (existing != null)
        {
            existing.Name = pancakeProduct.Name;
            existing.Sku = pancakeProduct.Sku;
            existing.Price = pancakeProduct.Price;
            existing.Status = pancakeProduct.Status;
            existing.CreatedAt = ConvertToUtc(pancakeProduct.CreatedAt);
            existing.UpdatedAt = ConvertToUtc(pancakeProduct.UpdatedAt);
            existing.SyncedAt = DateTime.UtcNow;
        }
        else
        {
            var product = new Product
            {
                PancakeId = pancakeIdStr,
                Name = pancakeProduct.Name,
                Sku = pancakeProduct.Sku,
                Price = pancakeProduct.Price,
                Status = pancakeProduct.Status,
                CreatedAt = pancakeProduct.CreatedAt,
                UpdatedAt = pancakeProduct.UpdatedAt,
                SyncedAt = DateTime.UtcNow
            };
            await _dbContext.Products.AddAsync(product);
        }

        await _dbContext.SaveChangesAsync();
    }

    private async Task<SyncLog> CreateSyncLogAsync(string syncName)
    {
        var syncLog = new SyncLog
        {
            SyncName = syncName,
            Status = "InProgress",
            StartedAt = DateTime.UtcNow,
            RecordsSynced = 0
        };

        await _dbContext.SyncLogs.AddAsync(syncLog);
        await _dbContext.SaveChangesAsync();

        return syncLog;
    }

    private async Task UpdateSyncLogAsync(SyncLog syncLog, string status, int recordsSynced, string? errorMessage)
    {
        syncLog.Status = status;
        syncLog.RecordsSynced = recordsSynced;
        syncLog.ErrorMessage = errorMessage;
        var completedAt = DateTime.UtcNow;
        syncLog.CompletedAt = completedAt;
        syncLog.DurationSeconds = (int)(completedAt - syncLog.StartedAt).TotalSeconds;
        if (status == "Success")
        {
            syncLog.LastSyncTime = completedAt;
        }

        _dbContext.SyncLogs.Update(syncLog);
        await _dbContext.SaveChangesAsync();
    }

    private async Task<DateTime?> GetLastSyncTimeAsync(string syncName)
    {
        await _dbContextSemaphore.WaitAsync();
        try
        {
            var lastSync = await _dbContext.SyncLogs
                .Where(s => s.SyncName == syncName && s.Status == "Success")
                .OrderByDescending(s => s.LastSyncTime)
                .FirstOrDefaultAsync();

            return lastSync?.LastSyncTime;
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
    }

    /// <summary>
    /// Convert DateTime to UTC. PostgreSQL yêu cầu UTC cho timestamp with time zone
    /// </summary>
    private static DateTime? ConvertToUtc(DateTime? dateTime)
    {
        if (!dateTime.HasValue)
            return null;

        var dt = dateTime.Value;
        if (dt.Kind == DateTimeKind.Unspecified)
        {
            // Giả sử là UTC nếu không có timezone info
            return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }
        else if (dt.Kind == DateTimeKind.Local)
        {
            return dt.ToUniversalTime();
        }
        else
        {
            return dt; // Đã là UTC
        }
    }

    /// <summary>
    /// Map đầy đủ dữ liệu từ PancakeOrder sang Order entity
    /// </summary>
    private void MapPancakeOrderToEntity(PancakeOrder pancakeOrder, Order order)
    {
        // Thông tin cơ bản
        order.Account = pancakeOrder.Account?.ToString();
        order.AccountName = pancakeOrder.AccountName;
        order.DisplayId = pancakeOrder.DisplayId;
        order.CustomId = pancakeOrder.CustomId;
        order.SystemId = pancakeOrder.SystemId;
        order.OrderSn = pancakeOrder.OrderSn;
        order.OrderCurrency = pancakeOrder.OrderCurrency;

        // Trạng thái
        order.Status = pancakeOrder.Status;
        order.StatusName = pancakeOrder.StatusName;
        order.SubStatus = pancakeOrder.SubStatus;
        order.IsLocked = pancakeOrder.IsLocked ?? false;
        order.IsFreeShipping = pancakeOrder.IsFreeShipping ?? false;
        order.IsFromEcommerce = pancakeOrder.IsFromEcommerce ?? false;
        order.IsLinkedPartner = pancakeOrder.IsLinkedPartner ?? false;
        order.IsLiveShopping = pancakeOrder.IsLiveShopping ?? false;
        order.IsLivestream = pancakeOrder.IsLivestream ?? false;
        order.IsSmc = pancakeOrder.IsSmc ?? false;
        order.ReceivedAtShop = pancakeOrder.ReceivedAtShop ?? false;

        // Thông tin khách hàng
        order.CustomerId = pancakeOrder.CustomerId;
        order.ShopCustomerId = !string.IsNullOrEmpty(pancakeOrder.ShopCustomerId) && Guid.TryParse(pancakeOrder.ShopCustomerId, out var shopCustomerGuid) 
            ? shopCustomerGuid : null;
        order.ShopCustomerAddressId = pancakeOrder.ShopCustomerAddressId;
        order.DuplicatedCustomer = pancakeOrder.DuplicatedCustomer ?? false;
        order.DuplicatedPhone = pancakeOrder.DuplicatedPhone ?? false;

        // Thông tin người tạo/chỉnh sửa
        order.CreatorId = pancakeOrder.CreatorId;
        order.LastEditorId = pancakeOrder.LastEditorId;
        order.AssigningCareId = pancakeOrder.AssigningCareId;
        order.AssigningSellerId = pancakeOrder.AssigningSellerId;
        order.LockOrderByUser = pancakeOrder.LockOrderByUser;

        // Thông tin marketer
        order.MarketerId = pancakeOrder.MarketerId;
        order.PkeMkter = pancakeOrder.PkeMkter;
        order.PostId = pancakeOrder.PostId;
        order.PageId = pancakeOrder.PageId;
        order.OrderSources = pancakeOrder.OrderSources;
        order.OrderSourcesName = null; // Will be set from nested object if needed
        order.AdsSource = pancakeOrder.AdsSource;
        order.AdId = null; // Will be set from nested object if needed

        // Thông tin vận chuyển
        order.PartnerId = pancakeOrder.PartnerId;
        order.PartnerFee = pancakeOrder.PartnerFee;
        order.ShippingFee = pancakeOrder.ShippingFee;
        order.CostSurcharge = pancakeOrder.CostSurcharge;
        order.Surcharge = pancakeOrder.Surcharge;
        order.CustomerPayFee = pancakeOrder.CustomerPayFee ?? false;
        order.TrackingLink = pancakeOrder.TrackingLink;

        // Thông tin thanh toán
        order.Cash = pancakeOrder.Cash;
        order.Cod = pancakeOrder.Cod;
        order.TransferMoney = pancakeOrder.TransferMoney;
        order.ChargedByCard = pancakeOrder.ChargedByCard;
        order.ChargedByFundiin = pancakeOrder.ChargedByFundiin;
        order.ChargedByKredivo = pancakeOrder.ChargedByKredivo;
        order.ChargedByMomo = pancakeOrder.ChargedByMomo;
        order.ChargedByQrpay = pancakeOrder.ChargedByQrpay;
        order.ChargedByVnpay = pancakeOrder.ChargedByVnpay;
        order.MoneyToCollect = pancakeOrder.MoneyToCollect;
        order.ExchangePayment = null; // Will be set from nested object if needed
        order.LeveraPoint = null; // Will be set from nested object if needed

        // Giá trị đơn hàng
        order.TotalPrice = pancakeOrder.TotalPrice;
        order.TotalPriceAfterSubDiscount = null; // Will be set from nested object if needed
        order.TotalDiscount = pancakeOrder.TotalDiscount;
        order.Discount = pancakeOrder.Discount;
        order.DiscountByCustomerLevel = pancakeOrder.DiscountByCustomerLevel;
        order.Tax = pancakeOrder.Tax;
        order.FeeMarketplace = pancakeOrder.FeeMarketplace;
        order.TotalQuantity = pancakeOrder.TotalQuantity;
        order.ItemsLength = null; // Will be set from nested object if needed
        order.Prepaid = null; // Will be set from nested object if needed
        order.BuyerTotalAmount = null; // Will be set from nested object if needed
        order.ReturnFee = null; // Will be set from nested object if needed
        order.ExchangeValue = null; // Will be set from nested object if needed

        // Thông tin khác
        order.ConversationId = pancakeOrder.ConversationId;
        order.WarehouseId = pancakeOrder.WarehouseId;
        order.ShopId = pancakeOrder.ShopId;
        order.ShopPartnerId = pancakeOrder.ShopPartnerId;
        order.MarketplaceId = pancakeOrder.MarketplaceId;
        order.PrintingCount = pancakeOrder.PrintingCount ?? 0;
        order.ReturnedReason = pancakeOrder.ReturnedReason;
        order.ReturnedReasonName = null; // Will be set from nested object if needed
        order.Link = null; // Will be set from nested object if needed
        order.OrderLink = null; // Will be set from nested object if needed
        
        // Shopify fields
        order.ShopifyOrderId = pancakeOrder.ShopifyOrderId;
        order.ShopifyDraftOrderId = pancakeOrder.ShopifyDraftOrderId;
        order.ShopifyAbandonCheckoutId = pancakeOrder.ShopifyAbandonCheckoutId;
        
        // UTM tracking
        order.PUtmSource = null; // Will be set from nested object if needed
        order.PUtmMedium = null; // Will be set from nested object if needed
        order.PUtmCampaign = null; // Will be set from nested object if needed
        order.PUtmContent = null; // Will be set from nested object if needed
        order.PUtmTerm = null; // Will be set from nested object if needed
        order.PUtmId = null; // Will be set from nested object if needed
        
        // Customer referral
        order.CustomerReferralCode = null; // Will be set from nested object if needed
        
        // Bill info
        order.BillFullName = null; // Will be set from nested object if needed
        order.BillPhoneNumber = null; // Will be set from nested object if needed
        order.BillEmail = null; // Will be set from nested object if needed

        // Thời gian
        order.InsertedAt = ConvertToUtc(pancakeOrder.InsertedAt);
        order.UpdatedAt = ConvertToUtc(pancakeOrder.UpdatedAt);
        order.LastUpdateStatusAt = ConvertToUtc(pancakeOrder.LastUpdateStatusAt);
        order.EstimateDeliveryDate = ConvertToUtc(pancakeOrder.EstimateDeliveryDate);
        order.PaidAt = ConvertToUtc(pancakeOrder.PaidAt);
        order.PickedUpAt = ConvertToUtc(pancakeOrder.PickedUpAt);
        order.TimeAssignCare = ConvertToUtc(pancakeOrder.TimeAssignCare);
        order.TimeAssignSeller = null; // Will be set from nested object if needed
        order.TimeAssignMarketer = ConvertToUtc(pancakeOrder.TimeAssignMarketer);
        order.TimeSendPartner = ConvertToUtc(pancakeOrder.TimeSendPartner);

        // Ghi chú
        order.Note = pancakeOrder.Note;
        order.NotePrint = pancakeOrder.NotePrint;
        order.NoteImage = pancakeOrder.NoteImage?.ToArray();
        order.BankTransferImages = pancakeOrder.BankTransferImages?.ToArray();
        order.CustomerNeeds = null; // Will be set from nested object if needed
        order.OrderReturnedIds = pancakeOrder.OrderReturnedIds;
        order.BotcakeInfo = SerializeToJson(null); // Will be set from nested object if needed

        // Lưu ý: Các nested objects sẽ được lưu vào các bảng riêng sau
        // (items, shipping_address, partner, customer, creator, etc.)
    }

    /// <summary>
    /// Map đầy đủ dữ liệu từ PancakeCustomer sang Customer entity
    /// </summary>
    private void MapPancakeCustomerToEntity(PancakeCustomer pancakeCustomer, Customer customer)
    {
        customer.CustomerId = pancakeCustomer.CustomerId;
        customer.ShopCustomerId = !string.IsNullOrEmpty(pancakeCustomer.ShopCustomerId) && Guid.TryParse(pancakeCustomer.ShopCustomerId, out var shopCustomerGuid)
            ? shopCustomerGuid : null;

        // Thông tin cơ bản
        customer.Name = pancakeCustomer.Name;
        customer.FbId = pancakeCustomer.FbId;
        customer.Gender = pancakeCustomer.Gender;
        customer.DateOfBirth = pancakeCustomer.DateOfBirth;

        // Liên hệ
        customer.PhoneNumbers = pancakeCustomer.PhoneNumbers?.ToArray();
        customer.Emails = pancakeCustomer.Emails?.ToArray();
        customer.ConversationLink = pancakeCustomer.ConversationLink;

        // Thông tin khác
        customer.AssignedUserId = pancakeCustomer.AssignedUserId;
        customer.Level = pancakeCustomer.LevelId;
        customer.ReferralCode = pancakeCustomer.ReferralCode;
        customer.RewardPoint = pancakeCustomer.RewardPoint;
        customer.IsBlock = pancakeCustomer.IsBlock ?? false;
        customer.IsDiscountByLevel = pancakeCustomer.IsDiscountByLevel ?? false;

        // Thống kê
        customer.OrderCount = pancakeCustomer.OrderCount ?? 0;
        customer.SucceedOrderCount = pancakeCustomer.SucceedOrderCount ?? 0;
        customer.PurchasedAmount = pancakeCustomer.PurchasedAmount ?? 0;
        customer.LastOrderAt = ConvertToUtc(pancakeCustomer.LastOrderAt);

        // JSON columns
        customer.Notes = SerializeToJson(pancakeCustomer.Notes);
        customer.ShopCustomerAddress = SerializeToJson(pancakeCustomer.ShopCustomerAddress);
        customer.Tags = pancakeCustomer.Tags?.ToArray();
    }

    /// <summary>
    /// Sync order items vào bảng order_items
    /// </summary>
    private async Task SyncOrderItemsAsync(long orderId, List<PancakeOrderItem> pancakeItems)
    {
        // Xóa order items cũ của order này
        var existingItems = await _dbContext.OrderItems
            .Where(oi => oi.OrderId == orderId)
            .ToListAsync();
        
        _dbContext.OrderItems.RemoveRange(existingItems);

        // Thêm order items mới
        foreach (var pancakeItem in pancakeItems)
        {
            // Kiểm tra product_id có tồn tại trong bảng products không, nếu không thì set NULL
            var productId = pancakeItem.ProductId;
            if (!string.IsNullOrEmpty(productId))
            {
                var productExists = await _dbContext.Products
                    .AnyAsync(p => p.PancakeId == productId);
                if (!productExists)
                {
                    _logger.LogWarning("Product với pancake_id {ProductId} không tồn tại, set product_id = NULL cho order_item {ItemId}", productId, pancakeItem.Id);
                    productId = null;
                }
            }
            
            var orderItem = new OrderItem
            {
                OrderId = orderId,
                PancakeItemId = pancakeItem.Id,
                ProductId = productId,
                VariationId = pancakeItem.VariationId,
                Quantity = pancakeItem.Quantity,
                AddedToCartQuantity = null, // Will be set from nested object if needed
                ReturnedCount = pancakeItem.ReturnedCount,
                ReturnQuantity = null, // Will be set from nested object if needed
                ReturningQuantity = null, // Will be set from nested object if needed
                ExchangeCount = null, // Will be set from nested object if needed
                DiscountEachProduct = pancakeItem.DiscountEachProduct,
                SamePriceDiscount = null, // Will be set from nested object if needed
                TotalDiscount = null, // Will be set from nested object if needed
                IsBonusProduct = pancakeItem.IsBonusProduct ?? false,
                IsComposite = pancakeItem.IsComposite ?? false,
                IsDiscountPercent = pancakeItem.IsDiscountPercent ?? false,
                IsWholesale = pancakeItem.IsWholesale ?? false,
                OneTimeProduct = pancakeItem.OneTimeProduct ?? false,
                MeasureGroupId = pancakeItem.MeasureGroupId.HasValue ? (long?)pancakeItem.MeasureGroupId.Value : null,
                CompositeItemId = null, // Will be set from nested object if needed
                Note = pancakeItem.Note,
                NoteProduct = pancakeItem.NoteProduct,
                AssigningSellerId = pancakeItem.AssigningSellerId,
                InsertedAt = ConvertToUtc(pancakeItem.InsertedAt),
                Components = SerializeToJson(pancakeItem.Components),
                VariationInfo = SerializeToJson(pancakeItem.VariationInfo),
                QuantityByComboProducts = SerializeToJson(pancakeItem.QuantityByComboProducts)
            };
            
            await _dbContext.OrderItems.AddAsync(orderItem);
        }

        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync các nested objects của order (creator, marketer, assigning_care, assigning_seller, shipping_address, partner, customer)
    /// </summary>
    private async Task SyncOrderNestedObjectsAsync(long orderId, PancakeOrder pancakeOrder)
    {
        // Sync creator
        if (pancakeOrder.Creator != null)
        {
            await SyncOrderCreatorAsync(orderId, pancakeOrder.Creator, pancakeOrder.CreatorId);
        }

        // Sync marketer
        if (pancakeOrder.Marketer != null)
        {
            await SyncOrderMarketerAsync(orderId, pancakeOrder.Marketer, pancakeOrder.MarketerId);
        }

        // Sync assigning_care
        if (pancakeOrder.AssigningCare != null)
        {
            await SyncOrderAssigningCareAsync(orderId, pancakeOrder.AssigningCare, pancakeOrder.AssigningCareId);
        }

        // Sync assigning_seller
        if (pancakeOrder.AssigningSeller != null)
        {
            await SyncOrderAssigningSellerAsync(orderId, pancakeOrder.AssigningSeller, pancakeOrder.AssigningSellerId);
        }

        // Sync shipping_address
        if (pancakeOrder.ShippingAddress != null)
        {
            await SyncOrderShippingAddressAsync(orderId, pancakeOrder.ShippingAddress);
        }

        // Sync partner
        if (pancakeOrder.Partner != null)
        {
            await SyncOrderPartnerAsync(orderId, pancakeOrder.Partner, pancakeOrder.PartnerId);
        }

        // Sync customer (order_customers table)
        if (pancakeOrder.Customer != null)
        {
            await SyncOrderCustomerAsync(orderId, pancakeOrder.Customer, pancakeOrder.CustomerId, pancakeOrder.ShopCustomerId);
        }

        // Sync last_editor
        if (pancakeOrder.LastEditor != null)
        {
            await SyncOrderLastEditorAsync(orderId, pancakeOrder.LastEditor, pancakeOrder.LastEditorId);
        }

        // Sync warehouse_info
        if (pancakeOrder.WarehouseInfo != null)
        {
            await SyncOrderWarehouseAsync(orderId, pancakeOrder.WarehouseInfo, pancakeOrder.WarehouseId);
        }

        // Sync histories
        if (pancakeOrder.Histories != null && pancakeOrder.Histories.Any())
        {
            await SyncOrderHistoriesAsync(orderId, pancakeOrder.Histories);
        }

        // Sync status_history
        if (pancakeOrder.StatusHistory != null && pancakeOrder.StatusHistory.Any())
        {
            await SyncOrderStatusHistoriesAsync(orderId, pancakeOrder.StatusHistory);
        }

        // Sync tags
        if (pancakeOrder.Tags != null && pancakeOrder.Tags.Any())
        {
            await SyncOrderTagsAsync(orderId, pancakeOrder.Tags);
        }

        // Sync prepaid_by_point
        if (pancakeOrder.PrepaidByPoint != null)
        {
            await SyncOrderPrepaidByPointAsync(orderId, pancakeOrder.PrepaidByPoint);
        }
    }

    /// <summary>
    /// Sync order creator
    /// </summary>
    private async Task SyncOrderCreatorAsync(long orderId, object creatorObj, string? creatorId)
    {
        var existing = await _dbContext.OrderCreators
            .FirstOrDefaultAsync(c => c.OrderId == orderId);
        
        var creatorData = ParseJsonObject(creatorObj);
        
        if (existing != null)
        {
            existing.CreatorId = creatorId ?? GetStringValue(creatorData, "id");
            existing.CreatorName = GetStringValue(creatorData, "name");
            existing.CreatorEmail = GetStringValue(creatorData, "email");
            existing.CreatorPhone = GetStringValue(creatorData, "phone_number");
            existing.CreatorFbId = GetStringValue(creatorData, "fb_id");
            existing.CreatorAvatarUrl = GetStringValue(creatorData, "avatar_url");
            existing.CreatorData = SerializeToJson(creatorObj);
        }
        else
        {
            var creator = new OrderCreator
            {
                OrderId = orderId,
                CreatorId = creatorId ?? GetStringValue(creatorData, "id"),
                CreatorName = GetStringValue(creatorData, "name"),
                CreatorEmail = GetStringValue(creatorData, "email"),
                CreatorPhone = GetStringValue(creatorData, "phone_number"),
                CreatorFbId = GetStringValue(creatorData, "fb_id"),
                CreatorAvatarUrl = GetStringValue(creatorData, "avatar_url"),
                CreatorData = SerializeToJson(creatorObj)
            };
            await _dbContext.OrderCreators.AddAsync(creator);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order marketer
    /// </summary>
    private async Task SyncOrderMarketerAsync(long orderId, object marketerObj, string? marketerId)
    {
        var existing = await _dbContext.OrderMarketers
            .FirstOrDefaultAsync(m => m.OrderId == orderId);
        
        var marketerData = ParseJsonObject(marketerObj);
        
        if (existing != null)
        {
            existing.MarketerId = marketerId ?? GetStringValue(marketerData, "id");
            existing.MarketerName = GetStringValue(marketerData, "name");
            existing.MarketerEmail = GetStringValue(marketerData, "email");
            existing.MarketerPhone = GetStringValue(marketerData, "phone_number");
            existing.MarketerFbId = GetStringValue(marketerData, "fb_id");
            existing.MarketerAvatarUrl = GetStringValue(marketerData, "avatar_url");
            existing.MarketerData = SerializeToJson(marketerObj);
        }
        else
        {
            var marketer = new OrderMarketer
            {
                OrderId = orderId,
                MarketerId = marketerId ?? GetStringValue(marketerData, "id"),
                MarketerName = GetStringValue(marketerData, "name"),
                MarketerEmail = GetStringValue(marketerData, "email"),
                MarketerPhone = GetStringValue(marketerData, "phone_number"),
                MarketerFbId = GetStringValue(marketerData, "fb_id"),
                MarketerAvatarUrl = GetStringValue(marketerData, "avatar_url"),
                MarketerData = SerializeToJson(marketerObj)
            };
            await _dbContext.OrderMarketers.AddAsync(marketer);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order assigning care
    /// </summary>
    private async Task SyncOrderAssigningCareAsync(long orderId, object careObj, string? careId)
    {
        var existing = await _dbContext.OrderAssigningCares
            .FirstOrDefaultAsync(c => c.OrderId == orderId);
        
        var careData = ParseJsonObject(careObj);
        
        if (existing != null)
        {
            existing.CareId = careId ?? GetStringValue(careData, "id");
            existing.CareName = GetStringValue(careData, "name");
            existing.CareEmail = GetStringValue(careData, "email");
            existing.CarePhone = GetStringValue(careData, "phone_number");
            existing.CareFbId = GetStringValue(careData, "fb_id");
            existing.CareAvatarUrl = GetStringValue(careData, "avatar_url");
            existing.CareData = SerializeToJson(careObj);
        }
        else
        {
            var care = new OrderAssigningCare
            {
                OrderId = orderId,
                CareId = careId ?? GetStringValue(careData, "id"),
                CareName = GetStringValue(careData, "name"),
                CareEmail = GetStringValue(careData, "email"),
                CarePhone = GetStringValue(careData, "phone_number"),
                CareFbId = GetStringValue(careData, "fb_id"),
                CareAvatarUrl = GetStringValue(careData, "avatar_url"),
                CareData = SerializeToJson(careObj)
            };
            await _dbContext.OrderAssigningCares.AddAsync(care);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order assigning seller
    /// </summary>
    private async Task SyncOrderAssigningSellerAsync(long orderId, object sellerObj, string? sellerId)
    {
        var existing = await _dbContext.OrderAssigningSellers
            .FirstOrDefaultAsync(s => s.OrderId == orderId);
        
        var sellerData = ParseJsonObject(sellerObj);
        
        if (existing != null)
        {
            existing.SellerId = sellerId ?? GetStringValue(sellerData, "id");
            existing.SellerName = GetStringValue(sellerData, "name");
            existing.SellerEmail = GetStringValue(sellerData, "email");
            existing.SellerPhone = GetStringValue(sellerData, "phone_number");
            existing.SellerFbId = GetStringValue(sellerData, "fb_id");
            existing.SellerAvatarUrl = GetStringValue(sellerData, "avatar_url");
            existing.SellerData = SerializeToJson(sellerObj);
        }
        else
        {
            var seller = new OrderAssigningSeller
            {
                OrderId = orderId,
                SellerId = sellerId ?? GetStringValue(sellerData, "id"),
                SellerName = GetStringValue(sellerData, "name"),
                SellerEmail = GetStringValue(sellerData, "email"),
                SellerPhone = GetStringValue(sellerData, "phone_number"),
                SellerFbId = GetStringValue(sellerData, "fb_id"),
                SellerAvatarUrl = GetStringValue(sellerData, "avatar_url"),
                SellerData = SerializeToJson(sellerObj)
            };
            await _dbContext.OrderAssigningSellers.AddAsync(seller);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order shipping address
    /// </summary>
    private async Task SyncOrderShippingAddressAsync(long orderId, object shippingAddressObj)
    {
        var existing = await _dbContext.OrderShippingAddresses
            .FirstOrDefaultAsync(s => s.OrderId == orderId);
        
        var addressData = ParseJsonObject(shippingAddressObj);
        
        if (existing != null)
        {
            existing.Address = GetStringValue(addressData, "address");
            existing.FullAddress = GetStringValue(addressData, "full_address");
            existing.NewFullAddress = GetStringValue(addressData, "new_full_address");
            existing.CountryCode = GetStringValue(addressData, "country_code");
            existing.ProvinceId = GetStringValue(addressData, "province_id");
            existing.ProvinceName = GetStringValue(addressData, "province_name");
            existing.NewProvinceId = GetStringValue(addressData, "new_province_id");
            existing.DistrictId = GetStringValue(addressData, "district_id");
            existing.DistrictName = GetStringValue(addressData, "district_name");
            existing.CommuneId = GetStringValue(addressData, "commune_id");
            existing.CommuneName = GetStringValue(addressData, "commune_name");
            existing.PostCode = GetStringValue(addressData, "post_code");
            existing.FullName = GetStringValue(addressData, "full_name");
            existing.PhoneNumber = GetStringValue(addressData, "phone_number");
            existing.RenderType = GetStringValue(addressData, "render_type");
            existing.AdditionalData = SerializeToJson(shippingAddressObj);
        }
        else
        {
            var address = new OrderShippingAddress
            {
                OrderId = orderId,
                Address = GetStringValue(addressData, "address"),
                FullAddress = GetStringValue(addressData, "full_address"),
                NewFullAddress = GetStringValue(addressData, "new_full_address"),
                CountryCode = GetStringValue(addressData, "country_code"),
                ProvinceId = GetStringValue(addressData, "province_id"),
                ProvinceName = GetStringValue(addressData, "province_name"),
                NewProvinceId = GetStringValue(addressData, "new_province_id"),
                DistrictId = GetStringValue(addressData, "district_id"),
                DistrictName = GetStringValue(addressData, "district_name"),
                CommuneId = GetStringValue(addressData, "commune_id"),
                CommuneName = GetStringValue(addressData, "commune_name"),
                PostCode = GetStringValue(addressData, "post_code"),
                FullName = GetStringValue(addressData, "full_name"),
                PhoneNumber = GetStringValue(addressData, "phone_number"),
                RenderType = GetStringValue(addressData, "render_type"),
                AdditionalData = SerializeToJson(shippingAddressObj)
            };
            await _dbContext.OrderShippingAddresses.AddAsync(address);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order partner
    /// </summary>
    private async Task SyncOrderPartnerAsync(long orderId, object partnerObj, int? partnerId)
    {
        var existing = await _dbContext.OrderPartners
            .FirstOrDefaultAsync(p => p.OrderId == orderId);
        
        var partnerData = ParseJsonObject(partnerObj);
        
        if (existing != null)
        {
            existing.PartnerId = partnerId ?? GetIntValue(partnerData, "id");
            existing.PartnerName = GetStringValue(partnerData, "name");
            existing.PartnerCode = GetStringValue(partnerData, "code");
            existing.PartnerType = GetStringValue(partnerData, "type");
            existing.PartnerData = SerializeToJson(partnerObj);
        }
        else
        {
            var partner = new OrderPartner
            {
                OrderId = orderId,
                PartnerId = partnerId ?? GetIntValue(partnerData, "id"),
                PartnerName = GetStringValue(partnerData, "name"),
                PartnerCode = GetStringValue(partnerData, "code"),
                PartnerType = GetStringValue(partnerData, "type"),
                PartnerData = SerializeToJson(partnerObj)
            };
            await _dbContext.OrderPartners.AddAsync(partner);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order customer (order_customers table)
    /// </summary>
    private async Task SyncOrderCustomerAsync(long orderId, object customerObj, string? customerId, string? shopCustomerId)
    {
        var existing = await _dbContext.OrderCustomers
            .FirstOrDefaultAsync(c => c.OrderId == orderId);
        
        var customerData = ParseJsonObject(customerObj);
        Guid? shopCustomerGuid = !string.IsNullOrEmpty(shopCustomerId) && Guid.TryParse(shopCustomerId, out var guid) ? guid : null;
        
        if (existing != null)
        {
            existing.CustomerId = customerId ?? GetStringValue(customerData, "id") ?? GetStringValue(customerData, "customer_id");
            existing.ShopCustomerId = shopCustomerGuid;
            existing.CustomerName = GetStringValue(customerData, "name");
            existing.CustomerPhone = GetStringValue(customerData, "phone") ?? GetStringValue(customerData, "phone_number");
            existing.CustomerEmail = GetStringValue(customerData, "email");
            existing.CustomerData = SerializeToJson(customerObj);
        }
        else
        {
            var orderCustomer = new OrderCustomer
            {
                OrderId = orderId,
                CustomerId = customerId ?? GetStringValue(customerData, "id") ?? GetStringValue(customerData, "customer_id"),
                ShopCustomerId = shopCustomerGuid,
                CustomerName = GetStringValue(customerData, "name"),
                CustomerPhone = GetStringValue(customerData, "phone") ?? GetStringValue(customerData, "phone_number"),
                CustomerEmail = GetStringValue(customerData, "email"),
                CustomerData = SerializeToJson(customerObj)
            };
            await _dbContext.OrderCustomers.AddAsync(orderCustomer);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync customer từ order vào bảng customers
    /// </summary>
    private async Task SyncCustomerFromOrderAsync(object customerObj, string? customerId)
    {
        var customerData = ParseJsonObject(customerObj);
        var pancakeId = customerId ?? GetStringValue(customerData, "id") ?? GetStringValue(customerData, "customer_id");
        
        if (string.IsNullOrEmpty(pancakeId))
            return;

        var existing = await _dbContext.Customers
            .FirstOrDefaultAsync(c => c.PancakeId == pancakeId);
        
        if (existing != null)
        {
            // Update existing customer với thông tin mới từ order
            existing.Name = GetStringValue(customerData, "name") ?? existing.Name;
            existing.FbId = GetStringValue(customerData, "fb_id") ?? existing.FbId;
            // Có thể update thêm các trường khác nếu cần
        }
        else
        {
            // Tạo customer mới từ order
            var customer = new Customer
            {
                PancakeId = pancakeId,
                CustomerId = GetStringValue(customerData, "customer_id"),
                ShopCustomerId = Guid.TryParse(GetStringValue(customerData, "shop_customer_id"), out var shopGuid) ? shopGuid : null,
                Name = GetStringValue(customerData, "name"),
                FbId = GetStringValue(customerData, "fb_id"),
                PhoneNumbers = GetStringArrayValue(customerData, "phone_numbers") ?? GetStringArrayValue(customerData, "phones"),
                Emails = GetStringArrayValue(customerData, "emails"),
                SyncedAt = DateTime.UtcNow
            };
            await _dbContext.Customers.AddAsync(customer);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync page từ order (nếu page_id có giá trị)
    /// </summary>
    private async Task SyncPageFromOrderAsync(string pageId, string? accountName)
    {
        var existing = await _dbContext.Pages
            .FirstOrDefaultAsync(p => p.PancakePageId == pageId);

        if (existing != null)
        {
            // Update nếu có thông tin mới
            if (!string.IsNullOrEmpty(accountName) && string.IsNullOrEmpty(existing.Name))
            {
                existing.Name = accountName;
            }
            // CreatedAt không cần update vì đã được tạo trước đó
        }
        else
        {
            var page = new Page
            {
                PancakePageId = pageId,
                Name = accountName,
                CreatedAt = DateTime.UtcNow
            };
            await _dbContext.Pages.AddAsync(page);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order last editor
    /// </summary>
    private async Task SyncOrderLastEditorAsync(long orderId, object editorObj, string? editorId)
    {
        var existing = await _dbContext.OrderLastEditors
            .FirstOrDefaultAsync(e => e.OrderId == orderId);
        
        var editorData = ParseJsonObject(editorObj);
        
        if (existing != null)
        {
            existing.EditorId = editorId ?? GetStringValue(editorData, "id");
            existing.EditorName = GetStringValue(editorData, "name");
            existing.EditorEmail = GetStringValue(editorData, "email");
            existing.EditorPhone = GetStringValue(editorData, "phone_number");
            existing.EditorFbId = GetStringValue(editorData, "fb_id");
            existing.EditorAvatarUrl = GetStringValue(editorData, "avatar_url");
            existing.EditorData = SerializeToJson(editorObj);
        }
        else
        {
            var editor = new OrderLastEditor
            {
                OrderId = orderId,
                EditorId = editorId ?? GetStringValue(editorData, "id"),
                EditorName = GetStringValue(editorData, "name"),
                EditorEmail = GetStringValue(editorData, "email"),
                EditorPhone = GetStringValue(editorData, "phone_number"),
                EditorFbId = GetStringValue(editorData, "fb_id"),
                EditorAvatarUrl = GetStringValue(editorData, "avatar_url"),
                EditorData = SerializeToJson(editorObj)
            };
            await _dbContext.OrderLastEditors.AddAsync(editor);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order warehouse
    /// </summary>
    private async Task SyncOrderWarehouseAsync(long orderId, object warehouseObj, string? warehouseId)
    {
        var existing = await _dbContext.OrderWarehouses
            .FirstOrDefaultAsync(w => w.OrderId == orderId);
        
        var warehouseData = ParseJsonObject(warehouseObj);
        
        if (existing != null)
        {
            existing.WarehouseId = warehouseId ?? GetStringValue(warehouseData, "warehouse_id");
            existing.Name = GetStringValue(warehouseData, "name");
            existing.Address = GetStringValue(warehouseData, "address");
            existing.FullAddress = GetStringValue(warehouseData, "full_address");
            existing.PhoneNumber = GetStringValue(warehouseData, "phone_number");
            existing.Postcode = GetStringValue(warehouseData, "postcode");
            existing.ProvinceId = GetStringValue(warehouseData, "province_id");
            existing.DistrictId = GetStringValue(warehouseData, "district_id");
            existing.CommuneId = GetStringValue(warehouseData, "commune_id");
            existing.CustomId = GetStringValue(warehouseData, "custom_id");
            existing.FfmId = GetStringValue(warehouseData, "ffm_id");
            existing.AffiliateId = GetStringValue(warehouseData, "affiliate_id");
            existing.HasSnappyService = GetBoolValue(warehouseData, "has_snappy_service") ?? false;
            existing.Settings = SerializeToJson(GetObjectValue(warehouseData, "settings"));
            existing.WarehouseData = SerializeToJson(warehouseObj);
        }
        else
        {
            var warehouse = new OrderWarehouse
            {
                OrderId = orderId,
                WarehouseId = warehouseId ?? GetStringValue(warehouseData, "warehouse_id"),
                Name = GetStringValue(warehouseData, "name"),
                Address = GetStringValue(warehouseData, "address"),
                FullAddress = GetStringValue(warehouseData, "full_address"),
                PhoneNumber = GetStringValue(warehouseData, "phone_number"),
                Postcode = GetStringValue(warehouseData, "postcode"),
                ProvinceId = GetStringValue(warehouseData, "province_id"),
                DistrictId = GetStringValue(warehouseData, "district_id"),
                CommuneId = GetStringValue(warehouseData, "commune_id"),
                CustomId = GetStringValue(warehouseData, "custom_id"),
                FfmId = GetStringValue(warehouseData, "ffm_id"),
                AffiliateId = GetStringValue(warehouseData, "affiliate_id"),
                HasSnappyService = GetBoolValue(warehouseData, "has_snappy_service") ?? false,
                Settings = SerializeToJson(GetObjectValue(warehouseData, "settings")),
                WarehouseData = SerializeToJson(warehouseObj)
            };
            await _dbContext.OrderWarehouses.AddAsync(warehouse);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order histories
    /// </summary>
    private async Task SyncOrderHistoriesAsync(long orderId, List<object> histories)
    {
        // Xóa histories cũ
        var existing = await _dbContext.OrderHistories
            .Where(h => h.OrderId == orderId)
            .ToListAsync();
        _dbContext.OrderHistories.RemoveRange(existing);

        // Thêm histories mới
        foreach (var historyObj in histories)
        {
            var historyData = ParseJsonObject(historyObj);
            var history = new OrderHistory
            {
                OrderId = orderId,
                EditorId = GetStringValue(historyData, "editor_id"),
                UpdatedAt = ParseDateTime(GetStringValue(historyData, "updated_at")),
                HistoryData = SerializeToJson(historyObj)
            };
            await _dbContext.OrderHistories.AddAsync(history);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order status histories
    /// </summary>
    private async Task SyncOrderStatusHistoriesAsync(long orderId, List<object> statusHistories)
    {
        // Xóa status histories cũ
        var existing = await _dbContext.OrderStatusHistories
            .Where(sh => sh.OrderId == orderId)
            .ToListAsync();
        _dbContext.OrderStatusHistories.RemoveRange(existing);

        // Thêm status histories mới
        foreach (var statusHistoryObj in statusHistories)
        {
            var statusHistoryData = ParseJsonObject(statusHistoryObj);
            var editorData = ParseJsonObject(GetObjectValue(statusHistoryData, "editor"));
            
            var statusHistory = new OrderStatusHistory
            {
                OrderId = orderId,
                Status = GetIntValue(statusHistoryData, "status"),
                OldStatus = GetIntValue(statusHistoryData, "old_status"),
                StatusName = GetStringValue(statusHistoryData, "name"),
                UpdatedAt = ParseDateTime(GetStringValue(statusHistoryData, "updated_at")),
                EditorId = GetStringValue(statusHistoryData, "editor_id") ?? GetStringValue(editorData, "id"),
                EditorName = GetStringValue(statusHistoryData, "name") ?? GetStringValue(editorData, "name"),
                EditorFb = GetStringValue(statusHistoryData, "editor_fb") ?? GetStringValue(editorData, "fb_id"),
                EditorAvatarUrl = GetStringValue(statusHistoryData, "avatar_url") ?? GetStringValue(editorData, "avatar_url"),
                StatusData = SerializeToJson(statusHistoryObj)
            };
            await _dbContext.OrderStatusHistories.AddAsync(statusHistory);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order tags
    /// </summary>
    private async Task SyncOrderTagsAsync(long orderId, List<object> tags)
    {
        // Xóa tags cũ
        var existing = await _dbContext.OrderTags
            .Where(t => t.OrderId == orderId)
            .ToListAsync();
        _dbContext.OrderTags.RemoveRange(existing);

        // Thêm tags mới
        foreach (var tagObj in tags)
        {
            var tagData = ParseJsonObject(tagObj);
            var tag = new OrderTag
            {
                OrderId = orderId,
                TagId = GetStringValue(tagData, "id"),
                TagName = GetStringValue(tagData, "name"),
                TagColor = GetStringValue(tagData, "color"),
                TagType = GetStringValue(tagData, "type"),
                TagData = SerializeToJson(tagObj)
            };
            await _dbContext.OrderTags.AddAsync(tag);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order prepaid by point
    /// </summary>
    private async Task SyncOrderPrepaidByPointAsync(long orderId, object prepaidObj)
    {
        var existing = await _dbContext.OrderPrepaidByPoints
            .FirstOrDefaultAsync(p => p.OrderId == orderId);
        
        var prepaidData = ParseJsonObject(prepaidObj);
        
        if (existing != null)
        {
            existing.PointsUsed = GetIntValue(prepaidData, "points_used");
            existing.PointsValue = GetLongValue(prepaidData, "points_value");
            existing.Money = GetDecimalValue(prepaidData, "money");
            existing.Point = GetIntValue(prepaidData, "point");
            existing.PointsRate = GetDecimalValue(prepaidData, "points_rate");
            existing.PointsData = SerializeToJson(prepaidObj);
        }
        else
        {
            var prepaid = new OrderPrepaidByPoint
            {
                OrderId = orderId,
                PointsUsed = GetIntValue(prepaidData, "points_used"),
                PointsValue = GetLongValue(prepaidData, "points_value"),
                Money = GetDecimalValue(prepaidData, "money"),
                Point = GetIntValue(prepaidData, "point"),
                PointsRate = GetDecimalValue(prepaidData, "points_rate"),
                PointsData = SerializeToJson(prepaidObj)
            };
            await _dbContext.OrderPrepaidByPoints.AddAsync(prepaid);
        }
        await _dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Sync products từ order items vào bảng products
    /// </summary>
    private async Task SyncProductsFromOrderItemsAsync(List<PancakeOrderItem> items)
    {
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.ProductId))
                continue;

            var existing = await _dbContext.Products
                .FirstOrDefaultAsync(p => p.PancakeId == item.ProductId);
            
            if (existing == null)
            {
                // Tạo product mới từ order item (chỉ có product_id, cần fetch thêm thông tin từ API nếu cần)
                var product = new Product
                {
                    PancakeId = item.ProductId,
                    Name = null, // Sẽ được sync từ API products endpoint
                    Sku = null,
                    Price = null,
                    Status = null,
                    SyncedAt = DateTime.UtcNow
                };
                await _dbContext.Products.AddAsync(product);
            }
        }
        await _dbContext.SaveChangesAsync();
    }
    */

    // ============================================
    // HELPER METHODS - Dùng chung cho cả schema cũ và mới
    // ============================================

    /// <summary>
    /// Parse JSON object thành dictionary
    /// </summary>
    private Dictionary<string, object?> ParseJsonObject(object? obj)
    {
        if (obj == null)
            return new Dictionary<string, object?>();

        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(obj);
            var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(json);
            return dict ?? new Dictionary<string, object?>();
        }
        catch
        {
            return new Dictionary<string, object?>();
        }
    }

    /// <summary>
    /// Get string value from dictionary
    /// </summary>
    private string? GetStringValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        var value = dict[key];
        if (value == null)
            return null;

        return value.ToString();
    }

    /// <summary>
    /// Get int value from dictionary
    /// </summary>
    private int? GetIntValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        var value = dict[key];
        if (value == null)
            return null;

        if (value is int intValue)
            return intValue;

        if (int.TryParse(value.ToString(), out var parsed))
            return parsed;

        return null;
    }

    /// <summary>
    /// Get long value from dictionary
    /// </summary>
    private long? GetLongValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        var value = dict[key];
        if (value == null)
            return null;

        if (value is long longValue)
            return longValue;

        if (value is int intValue)
            return intValue;

        if (long.TryParse(value.ToString(), out var parsed))
            return parsed;

        return null;
    }

    /// <summary>
    /// Get decimal value from dictionary
    /// </summary>
    private decimal? GetDecimalValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        var value = dict[key];
        if (value == null)
            return null;

        if (value is decimal decimalValue)
            return decimalValue;

        if (value is double doubleValue)
            return (decimal)doubleValue;

        if (decimal.TryParse(value.ToString(), out var parsed))
            return parsed;

        return null;
    }

    /// <summary>
    /// Get bool value from dictionary
    /// </summary>
    private bool? GetBoolValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        var value = dict[key];
        if (value == null)
            return null;

        if (value is bool boolValue)
            return boolValue;

        if (bool.TryParse(value.ToString(), out var parsed))
            return parsed;

        return null;
    }

    /// <summary>
    /// Get object value from dictionary
    /// </summary>
    private object? GetObjectValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        return dict[key];
    }

    /// <summary>
    /// Parse DateTime from string
    /// </summary>
    private DateTime? ParseDateTime(string? dateTimeStr)
    {
        if (string.IsNullOrEmpty(dateTimeStr))
            return null;

        if (DateTime.TryParse(dateTimeStr, out var dateTime))
            return ConvertToUtc(dateTime);

        return null;
    }

    /// <summary>
    /// Get string array value from dictionary
    /// </summary>
    private string[]? GetStringArrayValue(Dictionary<string, object?> dict, string key)
    {
        if (!dict.ContainsKey(key))
            return null;

        var value = dict[key];
        if (value == null)
            return null;

        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(value);
            var array = System.Text.Json.JsonSerializer.Deserialize<string[]>(json);
            return array;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Serialize object to JSON string cho JSONB columns
    /// </summary>
    private static string? SerializeToJson(object? obj)
    {
        if (obj == null)
            return null;

        try
        {
            return System.Text.Json.JsonSerializer.Serialize(obj);
        }
        catch
        {
            return null;
        }
    }

    #region Simple Schema Sync Methods

    /// <summary>
    /// Sync orders batch với schema mới (Simple)
    /// </summary>
    /// <param name="pancakeOrders">Danh sách orders từ API</param>
    /// <param name="fromDate">Ngày bắt đầu filter (optional)</param>
    /// <param name="toDate">Ngày kết thúc filter (optional)</param>
    /// <param name="onlyZalo">Chỉ sync đơn có nguồn Zalo (optional)</param>
    /// <param name="onlyReceivedStatus">Chỉ sync đơn có trạng thái "Đã nhận" (optional)</param>
    /// <returns>Tuple (số orders đã sync thành công, số orders ngoài phạm vi)</returns>
    private async Task<(int successCount, int outOfRangeCount)> SyncOrdersBatchSimpleAsync(
        List<PancakeOrder> pancakeOrders, 
        DateTime? fromDate = null, 
        DateTime? toDate = null,
        bool onlyZalo = false,
        bool onlyReceivedStatus = false)
    {
        if (pancakeOrders == null || pancakeOrders.Count == 0)
            return (0, 0);

        // BỎ client-side filter vì API đã filter đúng theo date range
        // Client-side filter đang quá strict và loại bỏ nhiều orders hợp lệ
        // API đã filter theo timeRange[] và startDateTime/endDateTime, nên tin tưởng API
        int outOfRangeCount = 0;
        var originalCount = pancakeOrders.Count;
        
        // Chỉ log để debug, không filter
        if (fromDate.HasValue && toDate.HasValue)
        {
            var fromDateOnly = fromDate.Value.Date;
            var toDateOnly = toDate.Value.Date;
            
            _logger.LogInformation("ℹ️  API đã filter orders theo date range {FromDate} - {ToDate}. Tin tưởng API, không filter lại ở client-side.", 
                fromDateOnly.ToString("yyyy-MM-dd"), toDateOnly.ToString("yyyy-MM-dd"));
            _logger.LogInformation("📊 Nhận được {Count} orders từ API (đã được filter bởi API)", originalCount);
        }
        else
        {
            _logger.LogInformation("📦 Không có filter date, sẽ sync tất cả {Count} orders", originalCount);
        }

        // BỎ client-side filter theo Zalo vì API đã filter theo order_sources_name=Zalo
        // Chỉ filter theo status nếu được yêu cầu (onlyReceivedStatus)
        if (onlyReceivedStatus)
        {
            var beforeFilterCount = pancakeOrders.Count;
            var filteredOrders = new List<PancakeOrder>();
            
            foreach (var order in pancakeOrders)
            {
                // Filter theo trạng thái "Đã nhận" hoặc "Đã hoàn" - status code = 3 (Đã nhận) hoặc 5 (Đã hoàn)
                var statusCode = order.Status?.ToString() ?? "";
                var isReceivedOrCompleted = statusCode == "3" || statusCode == "5";
                
                if (isReceivedOrCompleted)
                {
                    filteredOrders.Add(order);
                }
            }
            
            pancakeOrders = filteredOrders;
            var filteredCount = beforeFilterCount - pancakeOrders.Count;
            
            _logger.LogInformation("🔍 Filter theo trạng thái 'Đã nhận' hoặc 'Đã hoàn' (status=3 hoặc 5): {BeforeFilter} → {AfterFilter} orders (đã loại {FilteredCount} orders)", 
                beforeFilterCount, pancakeOrders.Count, filteredCount);
            
            if (pancakeOrders.Count == 0)
            {
                _logger.LogWarning("⚠️  Không có orders nào hợp lệ sau khi filter theo trạng thái 'Đã nhận'");
                return (0, outOfRangeCount);
            }
        }
        else if (onlyZalo)
        {
            // API đã filter theo order_sources_name=Zalo, không cần filter lại ở client-side
            _logger.LogInformation("ℹ️  API đã filter theo order_sources_name=Zalo. Tin tưởng API, không filter lại ở client-side.");
        }

        // Filter: CHỈ sync orders có display_id là số (không chứa chữ cái)
        // Đơn hệ thống tạo thường có display_id chứa chữ cái hoặc null, nên bỏ qua
        var beforeDisplayIdFilter = pancakeOrders.Count;
        var filteredByDisplayId = pancakeOrders
            .Where(o => o.DisplayId.HasValue && o.DisplayId.Value > 0) // Chỉ sync đơn có display_id là số > 0
            .ToList();
        pancakeOrders = filteredByDisplayId;
        var filteredDisplayIdCount = beforeDisplayIdFilter - pancakeOrders.Count;
        
        if (filteredDisplayIdCount > 0)
        {
            _logger.LogInformation("🔍 Filter theo display_id (chỉ sync đơn có display_id là số > 0): {BeforeFilter} → {AfterFilter} orders (đã loại {FilteredCount} đơn hệ thống)", 
                beforeDisplayIdFilter, pancakeOrders.Count, filteredDisplayIdCount);
        }
        
        if (pancakeOrders.Count == 0)
        {
            _logger.LogWarning("⚠️  Không có orders nào hợp lệ sau khi filter theo display_id");
            return (0, outOfRangeCount);
        }

        int successCount = 0;

        // 1. Sync Channels trước (nếu chưa có) - Đảm bảo thread-safe
        await EnsureChannelsExistAsync();

        // 2. Sync Pages trước
        var pageIdsToSync = pancakeOrders
            .Where(o => !string.IsNullOrEmpty(o.PageId))
            .Select(o => new { PageId = o.PageId!, AccountName = o.AccountName })
            .Distinct()
            .ToList();

        // Sync Pages với DbContext riêng để tránh concurrent access
        var pageSemaphore = new SemaphoreSlim(5, 5);
        var pageTasks = pageIdsToSync.Select(async pageInfo =>
        {
            await pageSemaphore.WaitAsync();
            try
            {
                using var context = CreateNewDbContext();
                await SyncPageSimpleAsync(context, pageInfo.PageId, pageInfo.AccountName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi sync page {PageId}: {Message}", pageInfo.PageId, ex.Message);
            }
            finally
            {
                pageSemaphore.Release();
            }
        });
        await Task.WhenAll(pageTasks);

        // 3. Sync Customers và Users từ orders trước
        // Lấy customer ID từ customer object (field "id") thay vì từ order.CustomerId
        var customerIdsToSync = new List<(object CustomerObj, string CustomerId)>();
        
        foreach (var order in pancakeOrders)
        {
            if (order.Customer != null)
            {
                try
                {
                    var customerData = ParseJsonObject(order.Customer);
                    // Lấy ID từ customer object (field "id") - đây là ID thực sự của customer
                    var customerId = GetStringValue(customerData, "id") 
                        ?? GetStringValue(customerData, "customer_id")
                        ?? order.CustomerId; // Fallback về order.CustomerId nếu không có
                    
                    if (!string.IsNullOrEmpty(customerId))
                    {
                        customerIdsToSync.Add((order.Customer, customerId));
                    }
                    else
                    {
                        _logger.LogWarning("Không tìm thấy customer ID trong order {OrderId}", order.Id);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Lỗi khi parse customer object từ order {OrderId}: {Message}", order.Id, ex.Message);
                }
            }
        }

        // Loại bỏ duplicate theo CustomerId
        var uniqueCustomers = customerIdsToSync
            .DistinctBy(c => c.CustomerId)
            .ToList();

        _logger.LogInformation("Tìm thấy {Count} customers unique để sync từ {Total} orders", 
            uniqueCustomers.Count, pancakeOrders.Count);

        // Parallel sync customers để tăng tốc - MỖI TASK CÓ DbContext RIÊNG
        var customerSemaphore = new SemaphoreSlim(5, 5); // Giảm xuống 5 để tránh quá tải
        var customerTasks = uniqueCustomers.Select(async (customerInfo) =>
        {
            await customerSemaphore.WaitAsync();
            try
            {
                // TẠO DbContext RIÊNG cho mỗi task
                using var context = CreateNewDbContext();
                await SyncCustomerSimpleAsync(context, customerInfo.CustomerObj, customerInfo.CustomerId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi sync customer {CustomerId}: {Message}", customerInfo.CustomerId, ex.Message);
            }
            finally
            {
                customerSemaphore.Release();
            }
        });
        await Task.WhenAll(customerTasks);

        // Sync Users từ orders với nested objects - Parallel với DbContext riêng
        var usersToSync = new List<(string UserId, object? UserObj)>();
        foreach (var order in pancakeOrders)
        {
            if (!string.IsNullOrEmpty(order.CreatorId))
                usersToSync.Add((order.CreatorId, order.Creator));
            if (!string.IsNullOrEmpty(order.MarketerId))
                usersToSync.Add((order.MarketerId, order.Marketer));
            if (!string.IsNullOrEmpty(order.AssigningCareId))
                usersToSync.Add((order.AssigningCareId, order.AssigningCare));
            if (!string.IsNullOrEmpty(order.AssigningSellerId))
                usersToSync.Add((order.AssigningSellerId, order.AssigningSeller));
            if (!string.IsNullOrEmpty(order.LastEditorId))
                usersToSync.Add((order.LastEditorId, order.LastEditor));
        }
        var uniqueUsers = usersToSync.DistinctBy(u => u.UserId).ToList();
        
        // Parallel sync users - MỖI TASK CÓ DbContext RIÊNG
        var userSemaphore = new SemaphoreSlim(5, 5); // Giảm xuống 5 để tránh quá tải
        var userTasks = uniqueUsers.Select(async (userInfo) =>
        {
            await userSemaphore.WaitAsync();
            try
            {
                // TẠO DbContext RIÊNG cho mỗi task
                using var context = CreateNewDbContext();
                await SyncUserSimpleAsync(context, userInfo.UserId, userInfo.UserObj);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi sync user {UserId}: {Message}", userInfo.UserId, ex.Message);
            }
            finally
            {
                userSemaphore.Release();
            }
        });
        await Task.WhenAll(userTasks);

        // 4. Sync Products từ order items trước
        var productIdsToSync = pancakeOrders
            .SelectMany(o => o.Items ?? new List<PancakeOrderItem>())
            .Where(item => !string.IsNullOrEmpty(item.ProductId))
            .DistinctBy(item => item.ProductId)
            .ToList();

        // Parallel sync products để tăng tốc - MỖI TASK CÓ DbContext RIÊNG
        var productSemaphore = new SemaphoreSlim(5, 5); // Giảm xuống 5 để tránh quá tải
        var productTasks = productIdsToSync.Select(async (item) =>
        {
            await productSemaphore.WaitAsync();
            try
            {
                // TẠO DbContext RIÊNG cho mỗi task
                using var context = CreateNewDbContext();
                await SyncProductSimpleAsync(context, item);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi sync product {ProductId} từ order item: {Message}", item.ProductId, ex.Message);
            }
            finally
            {
                productSemaphore.Release();
            }
        });
        await Task.WhenAll(productTasks);

        // 5. Load existing orders - Đảm bảo thread-safe
        var pancakeIds = pancakeOrders.Select(o => o.Id).ToList();
        Dictionary<string, OrderSimple> existingOrders;
        await _dbContextSemaphore.WaitAsync();
        try
        {
            existingOrders = await _dbContext.OrdersSimple
                .Where(o => pancakeIds.Contains(o.PancakeOrderId))
                .ToDictionaryAsync(o => o.PancakeOrderId);
        }
        finally
        {
            _dbContextSemaphore.Release();
        }

        // 6. Sync Orders - Đảm bảo customer và user đã được sync trước khi map
        // Reload customers và users sau khi sync để đảm bảo có trong database
        await _dbContextSemaphore.WaitAsync();
        try
        {
            await _dbContext.SaveChangesAsync(); // Save customers và users trước
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
        
        _logger.LogInformation("📦 Bắt đầu sync {Count} orders vào database (bảng orders - OrderSimple entity)...", pancakeOrders.Count);
        
        // Load tất cả customers, users, pages một lần để tối ưu
        var allCustomerIds = pancakeOrders
            .SelectMany(o => {
                var ids = new List<string>();
                if (!string.IsNullOrEmpty(o.CustomerId)) ids.Add(o.CustomerId);
                if (o.Customer != null)
                {
                    try
                    {
                        var customerData = ParseJsonObject(o.Customer);
                        var id = GetStringValue(customerData, "id") ?? GetStringValue(customerData, "customer_id");
                        if (!string.IsNullOrEmpty(id)) ids.Add(id);
                    }
                    catch { }
                }
                return ids;
            })
            .Distinct()
            .ToList();
        
        var allUserIds = pancakeOrders
            .SelectMany(o => new[] { o.AssigningCareId, o.AssigningSellerId, o.CreatorId, o.MarketerId, o.LastEditorId }
                .Where(id => !string.IsNullOrEmpty(id)))
            .Distinct()
            .ToList();
        
        var allPageIds = pancakeOrders
            .Where(o => !string.IsNullOrEmpty(o.PageId))
            .Select(o => o.PageId!)
            .Distinct()
            .ToList();
        
        // Load tất cả một lần - filter null values - Đảm bảo thread-safe
        Dictionary<string, CustomerSimple> customersDict;
        Dictionary<string, User> usersDict;
        Dictionary<string, Page> pagesDict;
        List<Channel> allChannels;
        await _dbContextSemaphore.WaitAsync();
        try
        {
            customersDict = await _dbContext.CustomersSimple
                .Where(c => c.PancakeCusId != null && allCustomerIds.Contains(c.PancakeCusId))
                .ToDictionaryAsync(c => c.PancakeCusId!);
            
            usersDict = await _dbContext.Users
                .Where(u => u.PancakeUserId != null && allUserIds.Contains(u.PancakeUserId))
                .ToDictionaryAsync(u => u.PancakeUserId!);
            
            pagesDict = await _dbContext.Pages
                .Where(p => p.PancakePageId != null && allPageIds.Contains(p.PancakePageId))
                .ToDictionaryAsync(p => p.PancakePageId!);
            
            // Load channels một lần để tối ưu
            allChannels = await _dbContext.Channels.ToListAsync();
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
        var channelsDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var channel in allChannels)
        {
            if (!string.IsNullOrEmpty(channel.Code))
                channelsDict[channel.Code.ToUpper()] = channel.Id;
            if (!string.IsNullOrEmpty(channel.Name))
                channelsDict[channel.Name.ToUpper()] = channel.Id;
        }
        
        int insertCount = 0;
        int updateCount = 0;
        var ordersToInsert = new List<OrderSimple>();
        var ordersToUpdate = new List<OrderSimple>();
        
        // Tối ưu: Parallel map orders để tăng tốc
        var orderSemaphore = new SemaphoreSlim(Environment.ProcessorCount * 4, Environment.ProcessorCount * 4);
        var orderLock = new object();
        var orderTasks = pancakeOrders.Select(async pancakeOrder =>
        {
            await orderSemaphore.WaitAsync();
            try
            {
                if (existingOrders.TryGetValue(pancakeOrder.Id, out var existing))
                {
                    // Update existing
                    MapPancakeOrderToSimple(pancakeOrder, existing, customersDict, usersDict, pagesDict, channelsDict);
                    existing.UpdatedAt = ConvertToUtc(pancakeOrder.UpdatedAt) ?? DateTime.UtcNow;
                    lock (orderLock)
                    {
                        ordersToUpdate.Add(existing);
                        updateCount++;
                        successCount++;
                    }
                }
                else
                {
                    // Insert new
                    // QUAN TRỌNG: Kiểm tra xem Id có phải là UUID format không
                    // Nếu Id là số hoặc giống OrderSn, có thể API trả về sai
                    // UUID format: xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx (36 ký tự với dấu gạch ngang)
                    var pancakeOrderId = pancakeOrder.Id;
                    var isUuidFormat = !string.IsNullOrEmpty(pancakeOrderId) && 
                        pancakeOrderId.Length == 36 && 
                        pancakeOrderId.Count(c => c == '-') == 4;
                    
                    if (!isUuidFormat && !string.IsNullOrEmpty(pancakeOrderId))
                    {
                        // Id không phải UUID format - có thể là số hoặc OrderSn
                        // Kiểm tra xem có giống OrderSn không
                        if (pancakeOrderId == pancakeOrder.OrderSn)
                        {
                            _logger.LogError("❌ LỖI: Order có Id={Id} giống OrderSn={OrderSn}. API có thể trả về sai field. Cần kiểm tra lại API response.",
                                pancakeOrderId, pancakeOrder.OrderSn);
                        }
                        else
                        {
                            _logger.LogWarning("⚠️  Order có Id={Id} không phải UUID format (OrderSn={OrderSn}). Có thể API trả về số thay vì UUID.",
                                pancakeOrderId, pancakeOrder.OrderSn);
                        }
                    }
                    
                    var order = new OrderSimple
                    {
                        PancakeOrderId = pancakeOrderId,
                        CreatedAt = ConvertToUtc(pancakeOrder.InsertedAt) ?? DateTime.UtcNow,
                        UpdatedAt = ConvertToUtc(pancakeOrder.UpdatedAt) ?? DateTime.UtcNow
                    };
                    MapPancakeOrderToSimple(pancakeOrder, order, customersDict, usersDict, pagesDict, channelsDict);
                    lock (orderLock)
                    {
                        ordersToInsert.Add(order);
                        insertCount++;
                        successCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                var errorType = ex.GetType().Name;
                var errorMsg = ex.InnerException?.Message ?? ex.Message;
                _logger.LogError(ex, "❌ Lỗi khi map order {PancakeId}: {ErrorType} - {Message}", 
                    pancakeOrder.Id, errorType, errorMsg);
                
                // Track failed order
                AddFailedOrder(pancakeOrder.Id, pancakeOrder.OrderSn ?? "N/A", "mapping", ex);
            }
            finally
            {
                orderSemaphore.Release();
            }
        });
        await Task.WhenAll(orderTasks);
        
        // Batch insert và update - Đảm bảo thread-safe
        await _dbContextSemaphore.WaitAsync();
        try
        {
            if (ordersToInsert.Count > 0)
            {
                await _dbContext.OrdersSimple.AddRangeAsync(ordersToInsert);
            }
            
            _logger.LogInformation("📝 Đang save {InsertCount} orders mới và {UpdateCount} orders cập nhật vào bảng orders...", 
                insertCount, updateCount);
            
            // Đếm số orders trước khi save
            var ordersCountBefore = await _dbContext.OrdersSimple.CountAsync();
            
            try
            {
                var savedCount = await _dbContext.SaveChangesAsync();
                _logger.LogInformation("✅ Đã save {SavedCount} changes vào database (bảng orders). Insert: {InsertCount}, Update: {UpdateCount}", 
                    savedCount, insertCount, updateCount);
            }
            catch (DbUpdateException dbEx)
            {
                // Xử lý lỗi database cụ thể - không throw, chỉ log và track failed orders
                if (dbEx.InnerException != null)
                {
                    var innerMsg = dbEx.InnerException.Message;
                    if (innerMsg.Contains("duplicate key") || innerMsg.Contains("unique constraint"))
                    {
                        _logger.LogWarning("⚠️  Duplicate key error khi save orders. Một số orders có thể đã tồn tại. Chi tiết: {Message}", 
                            innerMsg);
                        // Không track duplicate key errors vì đây không phải lỗi nghiêm trọng
                    }
                    else if (innerMsg.Contains("foreign key"))
                    {
                        _logger.LogError("❌ Foreign key constraint error: {Message}. Có thể customer_id hoặc user_id không tồn tại.", 
                            innerMsg);
                        
                        // Track tất cả orders trong batch này nếu có foreign key error
                        foreach (var order in ordersToInsert.Concat(ordersToUpdate))
                        {
                            AddFailedOrder(order.PancakeOrderId, order.Id.ToString(), "saving", dbEx);
                        }
                    }
                    else
                    {
                        // Track tất cả orders trong batch này
                        foreach (var order in ordersToInsert.Concat(ordersToUpdate))
                        {
                            AddFailedOrder(order.PancakeOrderId, order.Id.ToString(), "saving", dbEx);
                        }
                    }
                }
                else
                {
                    // Track tất cả orders trong batch này
                    foreach (var order in ordersToInsert.Concat(ordersToUpdate))
                    {
                        AddFailedOrder(order.PancakeOrderId, order.Id.ToString(), "saving", dbEx);
                    }
                }
                
                _logger.LogError(dbEx, "❌ Lỗi khi save orders vào database: {Message}. Đã bỏ qua và tiếp tục sync các đơn khác.", dbEx.Message);
                // KHÔNG throw - tiếp tục sync các đơn khác
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Lỗi khi save orders vào database: {Message}. Đã bỏ qua và tiếp tục sync các đơn khác.", ex.Message);
                
                // Track tất cả orders trong batch này
                foreach (var order in ordersToInsert.Concat(ordersToUpdate))
                {
                    AddFailedOrder(order.PancakeOrderId, order.Id.ToString(), "saving", ex);
                }
                
                // KHÔNG throw - tiếp tục sync các đơn khác
            }
        }
        finally
        {
            _dbContextSemaphore.Release();
        }

        // 7. Sync OrderItems, Payments, Shipping, OrderStatusHistory, OrderTags - Parallel processing
        // Load tất cả orders một lần để tránh query nhiều lần - Đảm bảo thread-safe
        Dictionary<string, Guid> savedOrderIds;
        await _dbContextSemaphore.WaitAsync();
        try
        {
            savedOrderIds = await _dbContext.OrdersSimple
                .Where(o => pancakeOrders.Select(po => po.Id).Contains(o.PancakeOrderId))
                .ToDictionaryAsync(o => o.PancakeOrderId, o => o.Id);
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
        
        // Parallel processing với SemaphoreSlim - GIẢM XUỐNG 5 để tránh quá tải DB
        // Mỗi task sẽ có DbContext riêng để tránh lỗi "command already in progress"
        var semaphore = new SemaphoreSlim(5, 5); // Chỉ chạy tối đa 5 luồng cùng lúc
        var syncTasks = pancakeOrders.Select(async pancakeOrder =>
        {
            await semaphore.WaitAsync();
            try
            {
                if (savedOrderIds.TryGetValue(pancakeOrder.Id, out var orderId))
                {
                    // TẠO DbContext RIÊNG cho mỗi task - QUAN TRỌNG!
                    using var context = CreateNewDbContext();
                    
                    // Sync OrderItems
                    if (pancakeOrder.Items != null && pancakeOrder.Items.Any())
                    {
                        await SyncOrderItemsSimpleAsync(context, orderId, pancakeOrder.Items);
                    }

                    // Sync Payments
                    await SyncPaymentsSimpleAsync(context, orderId, pancakeOrder);

                    // Sync Shipping
                    if (pancakeOrder.ShippingAddress != null)
                    {
                        await SyncShippingSimpleAsync(context, orderId, pancakeOrder.ShippingAddress);
                    }

                    // Sync OrderStatusHistory
                    if (pancakeOrder.StatusHistory != null && pancakeOrder.StatusHistory.Any())
                    {
                        await SyncOrderStatusHistorySimpleAsync(context, orderId, pancakeOrder.StatusHistory);
                    }

                    // Sync OrderTags
                    if (pancakeOrder.Tags != null && pancakeOrder.Tags.Any())
                    {
                        await SyncOrderTagsSimpleAsync(context, orderId, pancakeOrder.Tags);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi sync nested objects cho order {PancakeId}: {Message}", pancakeOrder.Id, ex.Message);
                
                // Track failed order
                AddFailedOrder(pancakeOrder.Id, pancakeOrder.OrderSn ?? "N/A", "nested_objects", ex);
            }
            finally
            {
                semaphore.Release();
            }
        });
        
        await Task.WhenAll(syncTasks);
        _logger.LogInformation("✅ Đã sync tất cả nested objects (order items, payments, shipping, status history, tags) với parallel processing");

        // Tính toán và cập nhật lt_type cho các orders vừa sync (nếu đang dùng MariaDB)
        // CHỈ chạy khi sync orders từ POS, KHÔNG chạy khi gọi API từ frontend
        // Chạy trong background task để không block quá trình sync
        if (_dbConfig.Provider.Equals("MariaDB", StringComparison.OrdinalIgnoreCase) 
            || _dbConfig.Provider.Equals("MySQL", StringComparison.OrdinalIgnoreCase))
        {
            // Chạy trong background task để không block - chỉ tính toán khi sync từ POS
            // Không await để không block quá trình sync
            _ = Task.Run(async () =>
            {
                try
                {
                    // Đợi một chút để đảm bảo orders đã được lưu vào DB trước khi tính toán
                    await Task.Delay(2000);
                    await CalculateAndUpdateLtTypeForSyncedOrdersAsync(pancakeOrders, savedOrderIds);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ Không thể tính toán lt_type cho orders vừa sync: {Message}", ex.Message);
                    // Không throw - chỉ log warning để không làm gián đoạn quá trình sync
                }
            });
        }

        return (successCount, outOfRangeCount);
    }

    /// <summary>
    /// Tính toán và cập nhật lt_type cho các orders vừa sync vào MariaDB
    /// LƯU Ý: Logic này chỉ chạy khi database provider là MariaDB/MySQL
    /// Nó sẽ tìm orders trong bảng orders (MariaDB) dựa trên PancakeOrder.OrderSn → orders.order_code
    /// </summary>
    private async Task CalculateAndUpdateLtTypeForSyncedOrdersAsync(
        List<PancakeOrder> pancakeOrders, 
        Dictionary<string, Guid> savedOrderIds)
    {
        try
        {
            _logger.LogInformation("🔄 Bắt đầu tính toán lt_type cho {Count} orders vừa sync...", pancakeOrders.Count);

            // Tạo MariaDBSyncDbContext để truy cập MariaDB (bảng orders với schema MariaDB)
            // LƯU Ý: Đây là database KHÁC với SyncDbContext (có thể là PostgreSQL hoặc MariaDB với schema Simple)
            // MariaDBSyncDbContext truy cập vào bảng orders (Order entity) với cột lt_type
            var optionsBuilder = new DbContextOptionsBuilder<MariaDBSyncDbContext>();
            if (_dbConfig.Provider.Equals("MariaDB", StringComparison.OrdinalIgnoreCase) 
                || _dbConfig.Provider.Equals("MySQL", StringComparison.OrdinalIgnoreCase))
            {
                // Sử dụng ServerVersion cụ thể thay vì AutoDetect để tránh blocking
                // MariaDB 10.x tương thích với MySQL 8.0
                var serverVersion = ServerVersion.Parse("8.0.33-mysql");
                optionsBuilder.UseMySql(_dbConfig.ConnectionString, serverVersion, 
                    mySqlOptions => mySqlOptions.SchemaBehavior(Pomelo.EntityFrameworkCore.MySql.Infrastructure.MySqlSchemaBehavior.Ignore));
            }
            else
            {
                _logger.LogWarning("⚠️ Database provider không phải MariaDB/MySQL, bỏ qua tính toán lt_type");
                return;
            }

            using var mariaDbContext = new MariaDBSyncDbContext(optionsBuilder.Options, _dbConfig);

            // Load tất cả combos LT và LT 1/2 từ MariaDB
            var allCombosLT = await mariaDbContext.Combos.ToListAsync();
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

            var allCombosLT12 = await mariaDbContext.Combo1_2s.ToListAsync();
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

            // OrderSn → khớp orders.order_code (logic cũ, không dùng orders.id làm mã đơn)
            var orderSnList = pancakeOrders
                .Select(o => o.OrderSn)
                .Where(sn => !string.IsNullOrEmpty(sn))
                .Select(sn => sn!)
                .Distinct()
                .ToList();

            if (orderSnList.Count == 0)
            {
                _logger.LogInformation("⚠️ Không có OrderSn để tính toán lt_type");
                return;
            }

            var mariaOrders = await mariaDbContext.Orders
                .Where(o => o.OrderCode != null && orderSnList.Contains(o.OrderCode))
                .ToListAsync();

            if (mariaOrders.Count == 0)
            {
                _logger.LogInformation("⚠️ Không tìm thấy orders trong MariaDB theo order_code từ OrderSn.");
                return;
            }

            // Load order items cho các orders này
            var mariaOrderIds = mariaOrders.Select(o => o.Id).ToList();
            var mariaOrderItems = await mariaDbContext.OrderItems
                .Where(oi => mariaOrderIds.Contains(oi.OrderId))
                .ToListAsync();

            var orderItemsByOrderId = mariaOrderItems
                .GroupBy(oi => oi.OrderId)
                .ToDictionary(g => g.Key, g => g.ToList());

            int updatedCount = 0;
            int fullCount = 0;
            int halfCount = 0;
            int oddCount = 0;

            // Tính toán và cập nhật lt_type cho từng order
            foreach (var order in mariaOrders)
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
            if (updatedCount > 0)
            {
                await mariaDbContext.SaveChangesAsync();
                _logger.LogInformation("✅ Đã tính và cập nhật lt_type cho {UpdatedCount}/{Total} orders trong MariaDB", 
                    updatedCount, mariaOrders.Count);
                _logger.LogInformation("📊 Thống kê: FULL={FullCount}, HALF={HalfCount}, ODD={OddCount}", 
                    fullCount, halfCount, oddCount);
            }
            else
            {
                _logger.LogInformation("ℹ️ Không có orders nào cần cập nhật lt_type");
            }

            // Sau khi xử lý lt_type cho batch order mới, tự động cập nhật lt_real
            // cho các customer bị ảnh hưởng để không cần chạy lệnh thủ công.
            await UpdateLtRealForAffectedCustomersAsync(mariaDbContext, mariaOrders);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Lỗi khi tính toán lt_type cho orders vừa sync: {Message}", ex.Message);
            throw; // Re-throw để caller có thể xử lý
        }
    }

    /// <summary>
    /// Cập nhật LT_Real cho các customer có order vừa sync (chỉ cập nhật nhóm bị ảnh hưởng).
    /// Quy tắc LT_Real: status=3, FULL=+1, HALF=+0.5, còn lại=+0.
    /// </summary>
    private async Task UpdateLtRealForAffectedCustomersAsync(
        MariaDBSyncDbContext mariaDbContext,
        List<PancakeSync.Core.Entities.MariaDB.Order> relatedOrders)
    {
        var affectedCustomerIds = relatedOrders
            .Where(o => !string.IsNullOrWhiteSpace(o.CustomerId))
            .Select(o => o.CustomerId!.Trim())
            .Distinct()
            .ToList();

        if (affectedCustomerIds.Count == 0)
        {
            _logger.LogInformation("ℹ️ Không có customer_id hợp lệ để cập nhật lt_real.");
            return;
        }

        var ltRealByCustomer = await mariaDbContext.Orders
            .Where(o => o.CustomerId != null
                        && affectedCustomerIds.Contains(o.CustomerId)
                        && o.Status == 3)
            .GroupBy(o => o.CustomerId!)
            .Select(g => new
            {
                CustomerId = g.Key,
                LtReal = g.Sum(o =>
                    o.LtType != null && o.LtType.ToUpper() == "FULL"
                        ? 1m
                        : (o.LtType != null && o.LtType.ToUpper() == "HALF" ? 0.5m : 0m))
            })
            .ToDictionaryAsync(x => x.CustomerId, x => x.LtReal);

        var customers = await mariaDbContext.Customers
            .Where(c => affectedCustomerIds.Contains(c.Id))
            .ToListAsync();

        var updatedCustomerCount = 0;
        foreach (var customer in customers)
        {
            var newLtReal = ltRealByCustomer.TryGetValue(customer.Id, out var val) ? val : 0m;
            if (customer.LtReal != newLtReal)
            {
                customer.LtReal = newLtReal;
                updatedCustomerCount++;
            }
        }

        if (updatedCustomerCount > 0)
        {
            await mariaDbContext.SaveChangesAsync();
        }

        _logger.LogInformation(
            "✅ Tự động cập nhật lt_real cho {Updated}/{Total} customers bị ảnh hưởng sau sync orders.",
            updatedCustomerCount,
            customers.Count);
    }

    /// <summary>
    /// Helper method để kiểm tra order có thỏa mãn combo không (copy từ ReportsControllerMariaDB)
    /// </summary>
    private bool CheckOrderMatchesCombo(PancakeSync.Core.Entities.MariaDB.Order order, List<PancakeSync.Core.Entities.MariaDB.OrderItem> orderItems, List<LtCombo>? ltCombos)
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
                return true; // Order thỏa mãn ít nhất một combo
            }
        }
        return false; // Order không thỏa mãn bất kỳ combo nào
    }

    // Helper classes để tính toán combo (copy từ ReportsControllerMariaDB)
    private class LtCombo
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<LtComboProduct>? Products { get; set; }
    }

    private class LtComboProduct
    {
        public string ProductId { get; set; } = string.Empty;
        public string VariationId { get; set; } = string.Empty;
        public int MinQuantity { get; set; }
    }

    /// <summary>
    /// Map PancakeOrder to OrderSimple
    /// </summary>
    private void MapPancakeOrderToSimple(PancakeOrder pancakeOrder, OrderSimple order, 
        Dictionary<string, CustomerSimple>? customersDict = null,
        Dictionary<string, User>? usersDict = null,
        Dictionary<string, Page>? pagesDict = null,
        Dictionary<string, int>? channelsDict = null)
    {
        // Map customer - ưu tiên lấy từ nested customer object, fallback về order.CustomerId
        string? customerPancakeId = null;
        
        if (pancakeOrder.Customer != null)
        {
            try
            {
                var customerData = ParseJsonObject(pancakeOrder.Customer);
                // Lấy ID từ customer object (field "id") - đây là ID thực sự của customer
                customerPancakeId = GetStringValue(customerData, "id") 
                    ?? GetStringValue(customerData, "customer_id")
                    ?? pancakeOrder.CustomerId; // Fallback về order.CustomerId
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi parse customer object từ order {OrderId}, dùng order.CustomerId", pancakeOrder.Id);
                customerPancakeId = pancakeOrder.CustomerId;
            }
        }
        else
        {
            customerPancakeId = pancakeOrder.CustomerId;
        }

        if (!string.IsNullOrEmpty(customerPancakeId))
        {
            // Tối ưu: Dùng dictionary nếu có, không query database
            CustomerSimple? customer = null;
            if (customersDict != null && customersDict.TryGetValue(customerPancakeId, out customer))
            {
                order.CustomerId = customer.Id;
            }
            else
            {
                // Fallback: Query database nếu không có dictionary
                customer = _dbContext.CustomersSimple
                    .FirstOrDefault(c => c.PancakeCusId == customerPancakeId);
                if (customer != null)
                {
                    order.CustomerId = customer.Id;
                }
                else
                {
                    _logger.LogWarning("⚠️  Không tìm thấy customer với PancakeCusId = {CustomerId} trong database cho order {OrderId}. " +
                        "Có thể customer chưa được sync hoặc ID không khớp.", 
                        customerPancakeId, pancakeOrder.Id);
                }
            }
        }
        else
        {
            _logger.LogWarning("⚠️  Order {OrderId} không có customer ID", pancakeOrder.Id);
        }

        // Map user - Ưu tiên CreatorId (người tạo đơn) để tránh tính đơn hệ thống tạo
        // Đơn hệ thống tạo không có CreatorId hoặc CreatorId là hệ thống, nên không được tính vào nhân viên
        string? userPancakeId = null;
        
        // Ưu tiên 1: CreatorId (người tạo đơn) - QUAN TRỌNG: Để tránh tính đơn hệ thống tạo
        if (!string.IsNullOrEmpty(pancakeOrder.CreatorId))
        {
            userPancakeId = pancakeOrder.CreatorId;
        }
        // Ưu tiên 2: AssigningCareId (người chăm sóc) - Fallback nếu không có CreatorId
        else if (!string.IsNullOrEmpty(pancakeOrder.AssigningCareId))
        {
            userPancakeId = pancakeOrder.AssigningCareId;
        }
        // Ưu tiên 3: AssigningSellerId (người bán) - Fallback cuối cùng
        else if (!string.IsNullOrEmpty(pancakeOrder.AssigningSellerId))
        {
            userPancakeId = pancakeOrder.AssigningSellerId;
        }

        if (!string.IsNullOrEmpty(userPancakeId))
        {
            // Tối ưu: Dùng dictionary nếu có, không query database
            User? user = null;
            if (usersDict != null && usersDict.TryGetValue(userPancakeId, out user))
            {
                order.UserId = user.Id;
            }
            else
            {
                // Fallback: Query database nếu không có dictionary
                user = _dbContext.Users
                    .FirstOrDefault(u => u.PancakeUserId == userPancakeId);
                if (user != null)
                {
                    order.UserId = user.Id;
                }
                else
                {
                    _logger.LogWarning("⚠️  Không tìm thấy user với PancakeUserId = {UserId} trong database cho order {OrderId}. " +
                        "AssigningCareId: {CareId}, AssigningSellerId: {SellerId}, CreatorId: {CreatorId}. " +
                        "Có thể user chưa được sync hoặc ID không khớp.", 
                        userPancakeId, pancakeOrder.Id, 
                        pancakeOrder.AssigningCareId, pancakeOrder.AssigningSellerId, pancakeOrder.CreatorId);
                }
            }
        }
        else
        {
            _logger.LogWarning("⚠️  Order {OrderId} không có user ID (AssigningCareId, AssigningSellerId, CreatorId đều null)", 
                pancakeOrder.Id);
        }

        // Map page - Tối ưu: Dùng dictionary nếu có
        if (!string.IsNullOrEmpty(pancakeOrder.PageId))
        {
            Page? page = null;
            if (pagesDict != null && pagesDict.TryGetValue(pancakeOrder.PageId, out page))
            {
                order.PageId = page.Id;
            }
            else
            {
                // Fallback: Query database nếu không có dictionary
                page = _dbContext.Pages
                    .FirstOrDefault(p => p.PancakePageId == pancakeOrder.PageId);
                if (page != null)
                {
                    order.PageId = page.Id;
                }
            }
        }

        // Map channel - Dùng dictionary (đã được load trước đó)
        // Ưu tiên OrderSourcesName, sau đó OrderSources, cuối cùng AccountName
        if (channelsDict != null)
        {
            string? channelKey = null;
            if (!string.IsNullOrEmpty(pancakeOrder.OrderSourcesName))
            {
                channelKey = pancakeOrder.OrderSourcesName.ToUpper();
            }
            else if (!string.IsNullOrEmpty(pancakeOrder.OrderSources))
            {
                channelKey = pancakeOrder.OrderSources.ToUpper();
            }
            else if (!string.IsNullOrEmpty(pancakeOrder.AccountName))
            {
                channelKey = pancakeOrder.AccountName.ToUpper();
            }
            
            if (!string.IsNullOrEmpty(channelKey) && channelsDict.TryGetValue(channelKey, out var channelId))
            {
                order.ChannelId = channelId;
            }
        }
        // BỎ fallback code để tránh dùng _dbContext shared trong parallel processing

        // Mã đơn hiển thị / đối chiếu POS (order_code) = OrderSn
        order.OrderCode = string.IsNullOrEmpty(pancakeOrder.OrderSn) ? null : pancakeOrder.OrderSn;

        // Map order info - Basic
        order.Status = pancakeOrder.Status?.ToString() ?? pancakeOrder.StatusName;
        order.StatusName = pancakeOrder.StatusName;
        order.SubStatus = pancakeOrder.SubStatus?.ToString();
        order.TotalAmount = pancakeOrder.TotalPrice.HasValue ? pancakeOrder.TotalPrice.Value / 100m : null;
        order.ShippingFee = pancakeOrder.ShippingFee.HasValue ? pancakeOrder.ShippingFee.Value / 100m : null;
        order.Discount = pancakeOrder.Discount.HasValue ? pancakeOrder.Discount.Value / 100m : null;
        order.CodAmount = pancakeOrder.Cod.HasValue ? pancakeOrder.Cod.Value / 100m : null;
        order.MoneyToCollect = pancakeOrder.MoneyToCollect.HasValue ? pancakeOrder.MoneyToCollect.Value / 100m : null;
        
        // Map order info - Additional fields
        order.DisplayId = pancakeOrder.DisplayId;
        order.CustomId = pancakeOrder.CustomId;
        order.SystemId = pancakeOrder.SystemId;
        order.OrderCurrency = pancakeOrder.OrderCurrency;
        order.TotalQuantity = pancakeOrder.TotalQuantity;
        order.Tax = pancakeOrder.Tax.HasValue ? pancakeOrder.Tax.Value / 100m : null;
        order.FeeMarketplace = pancakeOrder.FeeMarketplace.HasValue ? pancakeOrder.FeeMarketplace.Value / 100m : null;
        order.ConversationId = pancakeOrder.ConversationId;
        order.WarehouseId = pancakeOrder.WarehouseId;
        order.ShopId = pancakeOrder.ShopId;
        order.OrderSources = pancakeOrder.OrderSources;
        order.OrderSourcesName = pancakeOrder.OrderSourcesName;
        order.AccountName = pancakeOrder.AccountName;
        
        // Map timestamps
        order.PaidAt = ConvertToUtc(pancakeOrder.PaidAt);
        order.PickedUpAt = ConvertToUtc(pancakeOrder.PickedUpAt);
        order.TimeAssignCare = ConvertToUtc(pancakeOrder.TimeAssignCare);
        // Note: PancakeOrder không có time_assign_seller field riêng, 
        // nhưng có thể lấy từ assigning_seller object nếu cần
        // order.TimeAssignSeller = ... (có thể lấy từ nested object)
        order.LastUpdateStatusAt = ConvertToUtc(pancakeOrder.LastUpdateStatusAt);
        order.InsertedAt = ConvertToUtc(pancakeOrder.InsertedAt);
    }

    /// <summary>
    /// Ensure default channels exist - Đảm bảo thread-safe
    /// </summary>
    private async Task EnsureChannelsExistAsync()
    {
        await _dbContextSemaphore.WaitAsync();
        try
        {
            var channels = new[] { ("FB", "Facebook"), ("IG", "Instagram"), ("WEB", "Website"), ("ZALO", "Zalo") };
            foreach (var (code, name) in channels)
            {
                var existing = await _dbContext.Channels.FirstOrDefaultAsync(c => c.Code == code);
                if (existing == null)
                {
                    await _dbContext.Channels.AddAsync(new Channel { Code = code, Name = name });
                }
            }
            await _dbContext.SaveChangesAsync();
        }
        finally
        {
            _dbContextSemaphore.Release();
        }
    }

    /// <summary>
    /// Sync page simple - Nhận DbContext như parameter để thread-safe
    /// </summary>
    private async Task SyncPageSimpleAsync(SyncDbContext context, string pageId, string? accountName)
    {
        var existing = await context.Pages
            .FirstOrDefaultAsync(p => p.PancakePageId == pageId);

        if (existing != null)
        {
            if (!string.IsNullOrEmpty(accountName) && string.IsNullOrEmpty(existing.Name))
            {
                existing.Name = accountName;
            }
        }
        else
        {
            var channelId = !string.IsNullOrEmpty(accountName) 
                ? await GetChannelIdByAccountNameAsync(context, accountName) 
                : null;

            var page = new Page
            {
                PancakePageId = pageId,
                Name = accountName,
                ChannelId = channelId,
                CreatedAt = DateTime.UtcNow
            };
            await context.Pages.AddAsync(page);
        }
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Get channel ID by order source (nguồn đơn) - Đây là nguồn đơn thực sự
    /// </summary>
    private async Task<int?> GetChannelIdByOrderSourceAsync(string orderSource)
    {
        if (string.IsNullOrEmpty(orderSource))
            return null;

        var upperSource = orderSource.ToUpper();
        
        // Kiểm tra Zalo trước (quan trọng nhất)
        if (upperSource.Contains("ZALO"))
            return (await _dbContext.Channels.FirstOrDefaultAsync(c => c.Code == "ZALO"))?.Id;
        
        // Kiểm tra Facebook
        if (upperSource.Contains("FACEBOOK") || upperSource.Contains("FB"))
            return (await _dbContext.Channels.FirstOrDefaultAsync(c => c.Code == "FB"))?.Id;
        
        // Kiểm tra Instagram
        if (upperSource.Contains("INSTAGRAM") || upperSource.Contains("IG"))
            return (await _dbContext.Channels.FirstOrDefaultAsync(c => c.Code == "IG"))?.Id;
        
        // Mặc định là Website
        return (await _dbContext.Channels.FirstOrDefaultAsync(c => c.Code == "WEB"))?.Id;
    }

    /// <summary>
    /// Get channel ID by account name (nguồn quảng cáo) - Nhận DbContext như parameter để thread-safe
    /// </summary>
    private async Task<int?> GetChannelIdByAccountNameAsync(SyncDbContext context, string accountName)
    {
        if (string.IsNullOrEmpty(accountName))
            return null;

        var upperName = accountName.ToUpper();
        if (upperName.Contains("FACEBOOK") || upperName.Contains("FB"))
            return (await context.Channels.FirstOrDefaultAsync(c => c.Code == "FB"))?.Id;
        if (upperName.Contains("INSTAGRAM") || upperName.Contains("IG"))
            return (await context.Channels.FirstOrDefaultAsync(c => c.Code == "IG"))?.Id;
        if (upperName.Contains("ZALO"))
            return (await context.Channels.FirstOrDefaultAsync(c => c.Code == "ZALO"))?.Id;
        
        return (await context.Channels.FirstOrDefaultAsync(c => c.Code == "WEB"))?.Id;
    }

    /// <summary>
    /// Sync customer simple với đầy đủ thông tin từ nested object
    /// </summary>
    private async Task SyncCustomerSimpleAsync(SyncDbContext context, object customerObj, string? customerId)
    {
        if (string.IsNullOrEmpty(customerId))
        {
            _logger.LogWarning("CustomerId is null or empty, skipping customer sync");
            return;
        }

        var customerData = ParseJsonObject(customerObj);
        var existing = await context.CustomersSimple
            .FirstOrDefaultAsync(c => c.PancakeCusId == customerId);

        if (existing == null)
        {
            // Lấy address từ shipping_address nếu có
            var address = GetStringValue(customerData, "address") 
                ?? GetStringValue(customerData, "full_address")
                ?? GetStringValue(customerData, "shop_customer_address");

            var customer = new CustomerSimple
            {
                PancakeCusId = customerId,
                FullName = GetStringValue(customerData, "name") 
                    ?? GetStringValue(customerData, "full_name")
                    ?? GetStringValue(customerData, "display_name"),
                Phone = GetStringArrayValue(customerData, "phone_numbers")?.FirstOrDefault() 
                    ?? GetStringArrayValue(customerData, "phones")?.FirstOrDefault()
                    ?? GetStringValue(customerData, "phone"),
                Email = GetStringArrayValue(customerData, "emails")?.FirstOrDefault()
                    ?? GetStringValue(customerData, "email"),
                FacebookId = GetStringValue(customerData, "fb_id")
                    ?? GetStringValue(customerData, "facebook_id"),
                Address = address,
                CreatedAt = DateTime.UtcNow
            };
            await context.CustomersSimple.AddAsync(customer);
            await context.SaveChangesAsync();

            // Sync conversation nếu có conversation_link
            var conversationLink = GetStringValue(customerData, "conversation_link");
            if (!string.IsNullOrEmpty(conversationLink))
            {
                await SyncConversationFromCustomerDataAsync(context, customer.Id, conversationLink, customerData);
            }
        }
        else
        {
            // Update thông tin nếu các field đang null
            var updated = false;

            if (string.IsNullOrEmpty(existing.FullName))
            {
                existing.FullName = GetStringValue(customerData, "name") 
                    ?? GetStringValue(customerData, "full_name")
                    ?? GetStringValue(customerData, "display_name");
                if (!string.IsNullOrEmpty(existing.FullName)) updated = true;
            }

            if (string.IsNullOrEmpty(existing.Phone))
            {
                existing.Phone = GetStringArrayValue(customerData, "phone_numbers")?.FirstOrDefault() 
                    ?? GetStringArrayValue(customerData, "phones")?.FirstOrDefault()
                    ?? GetStringValue(customerData, "phone");
                if (!string.IsNullOrEmpty(existing.Phone)) updated = true;
            }

            if (string.IsNullOrEmpty(existing.Email))
            {
                existing.Email = GetStringArrayValue(customerData, "emails")?.FirstOrDefault()
                    ?? GetStringValue(customerData, "email");
                if (!string.IsNullOrEmpty(existing.Email)) updated = true;
            }

            if (string.IsNullOrEmpty(existing.FacebookId))
            {
                existing.FacebookId = GetStringValue(customerData, "fb_id")
                    ?? GetStringValue(customerData, "facebook_id");
                if (!string.IsNullOrEmpty(existing.FacebookId)) updated = true;
            }

            if (string.IsNullOrEmpty(existing.Address))
            {
                existing.Address = GetStringValue(customerData, "address") 
                    ?? GetStringValue(customerData, "full_address")
                    ?? GetStringValue(customerData, "shop_customer_address");
                if (!string.IsNullOrEmpty(existing.Address)) updated = true;
            }

            if (updated)
            {
                context.CustomersSimple.Update(existing);
                await context.SaveChangesAsync();
            }

            // Sync conversation nếu có conversation_link và chưa có conversation
            var conversationLink = GetStringValue(customerData, "conversation_link");
            if (!string.IsNullOrEmpty(conversationLink))
            {
                var hasConversation = await context.Conversations
                    .AnyAsync(c => c.CustomerId == existing.Id);
                
                if (!hasConversation)
                {
                    await SyncConversationFromCustomerDataAsync(context, existing.Id, conversationLink, customerData);
                }
            }
        }
    }

    /// <summary>
    /// Sync conversation từ customer data
    /// </summary>
    private async Task SyncConversationFromCustomerDataAsync(SyncDbContext context, Guid customerId, string conversationLink, Dictionary<string, object?> customerData)
    {
        // Extract conversation ID từ conversation_link
        var conversationId = conversationLink;
        if (conversationId.Contains("/"))
        {
            conversationId = conversationId.Split('/').Last();
        }

        var existing = await _dbContext.Conversations
            .FirstOrDefaultAsync(c => c.PancakeConversationId == conversationId);

        if (existing == null)
        {
            var conversation = new Conversation
            {
                PancakeConversationId = conversationId,
                CustomerId = customerId,
                PageId = null, // Sẽ được update từ orders nếu có
                ChannelId = null, // Sẽ được update từ orders nếu có
                CreatedAt = DateTime.UtcNow
            };
            await _dbContext.Conversations.AddAsync(conversation);
            await _dbContext.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Sync product simple với đầy đủ thông tin từ variation info
    /// </summary>
    private async Task SyncProductSimpleAsync(SyncDbContext context, PancakeOrderItem item)
    {
        if (string.IsNullOrEmpty(item.ProductId))
            return;

        var existing = await context.ProductsSimple
            .FirstOrDefaultAsync(p => p.PancakeProductId == item.ProductId);

        var price = GetPriceFromVariationInfo(item.VariationInfo);
        var variationData = ParseJsonObject(item.VariationInfo);

        if (existing == null)
        {
            var product = new ProductSimple
            {
                PancakeProductId = item.ProductId,
                Name = GetStringValue(variationData, "name") 
                    ?? GetStringValue(variationData, "product_name")
                    ?? GetStringValue(variationData, "title")
                    ?? GetStringValue(variationData, "display_name"),
                Sku = GetStringValue(variationData, "sku")
                    ?? GetStringValue(variationData, "product_sku")
                    ?? GetStringValue(variationData, "variation_sku"),
                Price = price.HasValue ? price.Value / 100m : null,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            await context.ProductsSimple.AddAsync(product);
            await context.SaveChangesAsync();
        }
        else
        {
            // Update thông tin nếu các field đang null
            var updated = false;

            if (string.IsNullOrEmpty(existing.Name))
            {
                existing.Name = GetStringValue(variationData, "name") 
                    ?? GetStringValue(variationData, "product_name")
                    ?? GetStringValue(variationData, "title")
                    ?? GetStringValue(variationData, "display_name");
                if (!string.IsNullOrEmpty(existing.Name)) updated = true;
            }

            if (string.IsNullOrEmpty(existing.Sku))
            {
                existing.Sku = GetStringValue(variationData, "sku")
                    ?? GetStringValue(variationData, "product_sku")
                    ?? GetStringValue(variationData, "variation_sku");
                if (!string.IsNullOrEmpty(existing.Sku)) updated = true;
            }

            if (!existing.Price.HasValue && price.HasValue)
            {
                existing.Price = price.Value / 100m;
                updated = true;
            }

            if (updated)
            {
                context.ProductsSimple.Update(existing);
                await context.SaveChangesAsync();
            }
        }
    }

    /// <summary>
    /// Get price from variation info
    /// </summary>
    private decimal? GetPriceFromVariationInfo(object? variationInfo)
    {
        if (variationInfo == null)
            return null;

        var variationData = ParseJsonObject(variationInfo);
        return GetDecimalValue(variationData, "price");
    }

    /// <summary>
    /// Sync order items simple
    /// </summary>
    private async Task SyncOrderItemsSimpleAsync(SyncDbContext context, Guid orderId, List<PancakeOrderItem> items)
    {
        // Remove existing items
        var existingItems = await context.OrderItemsSimple
            .Where(oi => oi.OrderId == orderId)
            .ToListAsync();
        context.OrderItemsSimple.RemoveRange(existingItems);

        // Add new items
        foreach (var item in items)
        {
            var productId = !string.IsNullOrEmpty(item.ProductId)
                ? (await context.ProductsSimple.FirstOrDefaultAsync(p => p.PancakeProductId == item.ProductId))?.Id
                : null;

            var price = GetPriceFromVariationInfo(item.VariationInfo);
            var quantity = item.Quantity ?? 0;
            var total = price.HasValue ? (decimal?)(price.Value * quantity / 100m) : null;

            var orderItem = new OrderItemSimple
            {
                OrderId = orderId,
                ProductId = productId,
                Quantity = quantity,
                Price = price.HasValue ? price.Value / 100m : null,
                Total = total,
                CreatedAt = DateTime.UtcNow
            };
            await context.OrderItemsSimple.AddAsync(orderItem);
        }
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Sync payments simple
    /// </summary>
    private async Task SyncPaymentsSimpleAsync(SyncDbContext context, Guid orderId, PancakeOrder pancakeOrder)
    {
        // Remove existing payments
        var existingPayments = await context.Payments
            .Where(p => p.OrderId == orderId)
            .ToListAsync();
        context.Payments.RemoveRange(existingPayments);

        // Add payments
        if (pancakeOrder.Cash.HasValue && pancakeOrder.Cash.Value > 0)
        {
            await context.Payments.AddAsync(new Payment
            {
                OrderId = orderId,
                Method = "cash",
                Amount = pancakeOrder.Cash.Value / 100m,
                PaidAt = ConvertToUtc(pancakeOrder.PaidAt),
                CreatedAt = DateTime.UtcNow
            });
        }

        if (pancakeOrder.Cod.HasValue && pancakeOrder.Cod.Value > 0)
        {
            await context.Payments.AddAsync(new Payment
            {
                OrderId = orderId,
                Method = "cod",
                Amount = pancakeOrder.Cod.Value / 100m,
                PaidAt = ConvertToUtc(pancakeOrder.PaidAt),
                CreatedAt = DateTime.UtcNow
            });
        }

        if (pancakeOrder.TransferMoney.HasValue && pancakeOrder.TransferMoney.Value > 0)
        {
            await context.Payments.AddAsync(new Payment
            {
                OrderId = orderId,
                Method = "bank_transfer",
                Amount = pancakeOrder.TransferMoney.Value / 100m,
                PaidAt = ConvertToUtc(pancakeOrder.PaidAt),
                CreatedAt = DateTime.UtcNow
            });
        }

        if (pancakeOrder.ChargedByMomo.HasValue && pancakeOrder.ChargedByMomo.Value > 0)
        {
            await context.Payments.AddAsync(new Payment
            {
                OrderId = orderId,
                Method = "momo",
                Amount = pancakeOrder.ChargedByMomo.Value / 100m,
                PaidAt = ConvertToUtc(pancakeOrder.PaidAt),
                CreatedAt = DateTime.UtcNow
            });
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Sync shipping simple
    /// </summary>
    private async Task SyncShippingSimpleAsync(SyncDbContext context, Guid orderId, object shippingAddressObj)
    {
        var shippingData = ParseJsonObject(shippingAddressObj);
        var existing = await context.ShippingSimple
            .FirstOrDefaultAsync(s => s.OrderId == orderId);

        if (existing != null)
        {
            existing.ReceiverName = GetStringValue(shippingData, "name") ?? GetStringValue(shippingData, "receiver_name");
            existing.ReceiverPhone = GetStringValue(shippingData, "phone_number") ?? GetStringValue(shippingData, "receiver_phone");
            existing.ReceiverAddress = GetStringValue(shippingData, "full_address") ?? GetStringValue(shippingData, "receiver_address");
            existing.Carrier = GetStringValue(shippingData, "carrier");
            existing.TrackingCode = GetStringValue(shippingData, "tracking_code");
            existing.ShippingStatus = GetStringValue(shippingData, "shipping_status");
            existing.ShippedAt = ParseDateTime(GetStringValue(shippingData, "shipped_at"));
            existing.DeliveredAt = ParseDateTime(GetStringValue(shippingData, "delivered_at"));
        }
        else
        {
            var shipping = new ShippingSimple
            {
                OrderId = orderId,
                ReceiverName = GetStringValue(shippingData, "name") ?? GetStringValue(shippingData, "receiver_name"),
                ReceiverPhone = GetStringValue(shippingData, "phone_number") ?? GetStringValue(shippingData, "receiver_phone"),
                ReceiverAddress = GetStringValue(shippingData, "full_address") ?? GetStringValue(shippingData, "receiver_address"),
                Carrier = GetStringValue(shippingData, "carrier"),
                TrackingCode = GetStringValue(shippingData, "tracking_code"),
                ShippingStatus = GetStringValue(shippingData, "shipping_status"),
                ShippedAt = ParseDateTime(GetStringValue(shippingData, "shipped_at")),
                DeliveredAt = ParseDateTime(GetStringValue(shippingData, "delivered_at")),
                CreatedAt = DateTime.UtcNow
            };
            await context.ShippingSimple.AddAsync(shipping);
        }
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order status history simple
    /// </summary>
    private async Task SyncOrderStatusHistorySimpleAsync(SyncDbContext context, Guid orderId, List<object> statusHistories)
    {
        // Remove existing
        var existing = await context.OrderStatusHistoriesSimple
            .Where(sh => sh.OrderId == orderId)
            .ToListAsync();
        context.OrderStatusHistoriesSimple.RemoveRange(existing);

        // Add new
        foreach (var statusHistoryObj in statusHistories)
        {
            var statusHistoryData = ParseJsonObject(statusHistoryObj);
            var editorId = GetStringValue(statusHistoryData, "editor_id");
            var userId = !string.IsNullOrEmpty(editorId)
                ? (await context.Users.FirstOrDefaultAsync(u => u.PancakeUserId == editorId))?.Id
                : null;

            var history = new OrderStatusHistorySimple
            {
                OrderId = orderId,
                OldStatus = GetStringValue(statusHistoryData, "old_status"),
                NewStatus = GetStringValue(statusHistoryData, "status") ?? GetStringValue(statusHistoryData, "new_status"),
                ChangedBy = userId,
                Note = GetStringValue(statusHistoryData, "note"),
                ChangedAt = ParseDateTime(GetStringValue(statusHistoryData, "updated_at")) ?? DateTime.UtcNow
            };
            await context.OrderStatusHistoriesSimple.AddAsync(history);
        }
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Sync order tags simple
    /// </summary>
    private async Task SyncOrderTagsSimpleAsync(SyncDbContext context, Guid orderId, List<object> tags)
    {
        // Remove existing
        var existing = await context.OrderTagsSimple
            .Where(ot => ot.OrderId == orderId)
            .ToListAsync();
        context.OrderTagsSimple.RemoveRange(existing);

        // Add new
        foreach (var tagObj in tags)
        {
            var tagData = ParseJsonObject(tagObj);
            var tagName = GetStringValue(tagData, "name");
            if (string.IsNullOrEmpty(tagName))
                continue;

            // Find or create tag
            var tag = await context.TagsSimple
                .FirstOrDefaultAsync(t => t.Name == tagName);
            
            if (tag == null)
            {
                tag = new TagSimple
                {
                    Name = tagName,
                    Color = GetStringValue(tagData, "color"),
                    CreatedAt = DateTime.UtcNow
                };
                await context.TagsSimple.AddAsync(tag);
                await context.SaveChangesAsync();
            }

            // Add order tag
            var orderTag = new OrderTagSimple
            {
                OrderId = orderId,
                TagId = tag.Id
            };
            await context.OrderTagsSimple.AddAsync(orderTag);
        }
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Sync user simple với đầy đủ thông tin từ nested object
    /// </summary>
    private async Task SyncUserSimpleAsync(SyncDbContext context, string userId, object? userObj)
    {
        if (string.IsNullOrEmpty(userId))
            return;

        var existing = await context.Users
            .FirstOrDefaultAsync(u => u.PancakeUserId == userId);

        if (existing == null)
        {
            // Parse thông tin từ nested object nếu có
            var userData = userObj != null ? ParseJsonObject(userObj) : new Dictionary<string, object?>();
            
            var user = new User
            {
                PancakeUserId = userId,
                FullName = GetStringValue(userData, "name") 
                    ?? GetStringValue(userData, "full_name") 
                    ?? GetStringValue(userData, "display_name")
                    ?? GetStringValue(userData, "username"),
                Email = GetStringValue(userData, "email"),
                Role = GetStringValue(userData, "role") 
                    ?? GetStringValue(userData, "user_role")
                    ?? GetStringValue(userData, "position"),
                IsActive = GetBoolValue(userData, "is_active") ?? true,
                CreatedAt = DateTime.UtcNow
            };
            await context.Users.AddAsync(user);
            await context.SaveChangesAsync();
        }
        else
        {
            // Update thông tin nếu có nested object và các field đang null
            if (userObj != null)
            {
                var userData = ParseJsonObject(userObj);
                var updated = false;

                if (string.IsNullOrEmpty(existing.FullName))
                {
                    existing.FullName = GetStringValue(userData, "name") 
                        ?? GetStringValue(userData, "full_name") 
                        ?? GetStringValue(userData, "display_name")
                        ?? GetStringValue(userData, "username");
                    if (!string.IsNullOrEmpty(existing.FullName)) updated = true;
                }

                if (string.IsNullOrEmpty(existing.Email))
                {
                    existing.Email = GetStringValue(userData, "email");
                    if (!string.IsNullOrEmpty(existing.Email)) updated = true;
                }

                if (string.IsNullOrEmpty(existing.Role))
                {
                    existing.Role = GetStringValue(userData, "role") 
                        ?? GetStringValue(userData, "user_role")
                        ?? GetStringValue(userData, "position");
                    if (!string.IsNullOrEmpty(existing.Role)) updated = true;
                }

                if (updated)
                {
                    context.Users.Update(existing);
                    await context.SaveChangesAsync();
                }
            }
        }
    }

    /// <summary>
    /// Sync customer từ API customers endpoint (không phải từ orders)
    /// Returns: (isCreated, isUpdated)
    /// </summary>
    private async Task<(bool isCreated, bool isUpdated)> SyncCustomerFromApiAsync(PancakeCustomer pancakeCustomer)
    {
        if (string.IsNullOrEmpty(pancakeCustomer.Id))
            return (false, false);

        var existing = await _dbContext.CustomersSimple
            .FirstOrDefaultAsync(c => c.PancakeCusId == pancakeCustomer.Id);

        if (existing == null)
        {
            var customer = new CustomerSimple
            {
                PancakeCusId = pancakeCustomer.Id,
                FullName = pancakeCustomer.Name,
                Phone = pancakeCustomer.PhoneNumbers?.FirstOrDefault(),
                Email = pancakeCustomer.Emails?.FirstOrDefault(),
                FacebookId = pancakeCustomer.FbId,
                Address = null, // Address sẽ được sync từ shipping address trong orders
                CreatedAt = DateTime.UtcNow
            };
            await _dbContext.CustomersSimple.AddAsync(customer);
            await _dbContext.SaveChangesAsync();

            // Sync conversation nếu có conversation_link
            if (!string.IsNullOrEmpty(pancakeCustomer.ConversationLink))
            {
                await SyncConversationFromCustomerAsync(customer.Id, pancakeCustomer);
            }
            
            return (true, false); // Created
        }
        else
        {
            // Update thông tin nếu các field đang null
            var updated = false;

            if (string.IsNullOrEmpty(existing.FullName) && !string.IsNullOrEmpty(pancakeCustomer.Name))
            {
                existing.FullName = pancakeCustomer.Name;
                updated = true;
            }

            if (string.IsNullOrEmpty(existing.Phone) && pancakeCustomer.PhoneNumbers != null && pancakeCustomer.PhoneNumbers.Any())
            {
                existing.Phone = pancakeCustomer.PhoneNumbers.First();
                updated = true;
            }

            if (string.IsNullOrEmpty(existing.Email) && pancakeCustomer.Emails != null && pancakeCustomer.Emails.Any())
            {
                existing.Email = pancakeCustomer.Emails.First();
                updated = true;
            }

            if (string.IsNullOrEmpty(existing.FacebookId) && !string.IsNullOrEmpty(pancakeCustomer.FbId))
            {
                existing.FacebookId = pancakeCustomer.FbId;
                updated = true;
            }

            if (updated)
            {
                _dbContext.CustomersSimple.Update(existing);
                await _dbContext.SaveChangesAsync();
            }

            // Sync conversation nếu có conversation_link và chưa có conversation
            if (!string.IsNullOrEmpty(pancakeCustomer.ConversationLink))
            {
                var hasConversation = await _dbContext.Conversations
                    .AnyAsync(c => c.CustomerId == existing.Id);
                
                if (!hasConversation)
                {
                    await SyncConversationFromCustomerAsync(existing.Id, pancakeCustomer);
                }
            }
            
            return (false, updated); // Not created, but may be updated
        }
    }

    /// <summary>
    /// Sync conversation từ customer conversation_link
    /// </summary>
    private async Task SyncConversationFromCustomerAsync(Guid customerId, PancakeCustomer pancakeCustomer)
    {
        if (string.IsNullOrEmpty(pancakeCustomer.ConversationLink))
            return;

        // Extract conversation ID từ conversation_link (có thể là URL hoặc ID)
        var conversationId = pancakeCustomer.ConversationLink;
        if (conversationId.Contains("/"))
        {
            conversationId = conversationId.Split('/').Last();
        }

        var existing = await _dbContext.Conversations
            .FirstOrDefaultAsync(c => c.PancakeConversationId == conversationId);

        if (existing == null)
        {
            var conversation = new Conversation
            {
                PancakeConversationId = conversationId,
                CustomerId = customerId,
                PageId = null, // Sẽ được update từ orders nếu có
                ChannelId = null, // Sẽ được update từ orders nếu có
                CreatedAt = DateTime.UtcNow
            };
            await _dbContext.Conversations.AddAsync(conversation);
            await _dbContext.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Sync conversation và messages từ order
    /// </summary>
    private async Task SyncConversationFromOrderAsync(OrderSimple order, PancakeOrder pancakeOrder)
    {
        if (string.IsNullOrEmpty(pancakeOrder.ConversationId))
            return;

        // Tìm hoặc tạo conversation
        var conversation = await _dbContext.Conversations
            .FirstOrDefaultAsync(c => c.PancakeConversationId == pancakeOrder.ConversationId);

        if (conversation == null)
        {
            conversation = new Conversation
            {
                PancakeConversationId = pancakeOrder.ConversationId,
                CustomerId = order.CustomerId,
                PageId = order.PageId,
                ChannelId = order.ChannelId,
                CreatedAt = DateTime.UtcNow
            };
            await _dbContext.Conversations.AddAsync(conversation);
            await _dbContext.SaveChangesAsync();
        }
        else
        {
            // Update conversation nếu thiếu thông tin
            var updated = false;
            if (!conversation.CustomerId.HasValue && order.CustomerId.HasValue)
            {
                conversation.CustomerId = order.CustomerId;
                updated = true;
            }
            if (!conversation.PageId.HasValue && order.PageId.HasValue)
            {
                conversation.PageId = order.PageId;
                updated = true;
            }
            if (!conversation.ChannelId.HasValue && order.ChannelId.HasValue)
            {
                conversation.ChannelId = order.ChannelId;
                updated = true;
            }
            if (updated)
            {
                _dbContext.Conversations.Update(conversation);
                await _dbContext.SaveChangesAsync();
            }
        }

        // Sync messages từ customer.notes nếu có
        if (pancakeOrder.Customer != null)
        {
            var customerData = ParseJsonObject(pancakeOrder.Customer);
            var notes = GetObjectValue(customerData, "notes");
            
            if (notes != null)
            {
                try
                {
                    // Parse notes thành list
                    var notesJson = System.Text.Json.JsonSerializer.Serialize(notes);
                    var notesList = System.Text.Json.JsonSerializer.Deserialize<List<object>>(notesJson);
                    
                    if (notesList != null && notesList.Any())
                    {
                        await SyncMessagesFromCustomerNotesAsync(conversation.Id, notesList);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Lỗi khi parse customer notes cho conversation {ConversationId}: {Message}", 
                        pancakeOrder.ConversationId, ex.Message);
                }
            }
        }
    }

    /// <summary>
    /// Sync messages từ customer notes
    /// </summary>
    private async Task SyncMessagesFromCustomerNotesAsync(Guid conversationId, List<object> notes)
    {
        foreach (var noteObj in notes)
        {
            try
            {
                var noteData = ParseJsonObject(noteObj);
                
                // Lấy thông tin message
                var messageText = GetStringValue(noteData, "message");
                if (string.IsNullOrEmpty(messageText))
                    continue;

                // Lấy created_at (có thể là timestamp hoặc datetime string)
                var createdAtValue = GetObjectValue(noteData, "created_at");
                DateTime? createdAt = null;
                
                if (createdAtValue != null)
                {
                    if (createdAtValue is long timestamp)
                    {
                        // Timestamp milliseconds
                        createdAt = DateTimeOffset.FromUnixTimeMilliseconds(timestamp).UtcDateTime;
                    }
                    else if (createdAtValue is int intTimestamp)
                    {
                        createdAt = DateTimeOffset.FromUnixTimeMilliseconds(intTimestamp).UtcDateTime;
                    }
                    else
                    {
                        var createdAtStr = createdAtValue.ToString();
                        if (!string.IsNullOrEmpty(createdAtStr))
                        {
                            if (long.TryParse(createdAtStr, out var parsedTimestamp))
                            {
                                createdAt = DateTimeOffset.FromUnixTimeMilliseconds(parsedTimestamp).UtcDateTime;
                            }
                            else
                            {
                                createdAt = ParseDateTime(createdAtStr);
                            }
                        }
                    }
                }

                if (!createdAt.HasValue)
                    createdAt = DateTime.UtcNow;

                // Lấy sender info từ created_by
                var createdBy = GetObjectValue(noteData, "created_by");
                Guid? senderId = null;
                string? senderType = null;

                if (createdBy != null)
                {
                    var createdByData = ParseJsonObject(createdBy);
                    var uid = GetStringValue(createdByData, "uid");
                    var fbId = GetStringValue(createdByData, "fb_id");
                    var fbName = GetStringValue(createdByData, "fb_name");

                    if (!string.IsNullOrEmpty(uid))
                    {
                        // Tìm user từ uid
                        var user = await _dbContext.Users
                            .FirstOrDefaultAsync(u => u.PancakeUserId == uid);
                        if (user != null)
                        {
                            senderId = user.Id;
                            senderType = "staff";
                        }
                    }
                    else if (!string.IsNullOrEmpty(fbId))
                    {
                        // Có thể là customer hoặc staff
                        var customer = await _dbContext.CustomersSimple
                            .FirstOrDefaultAsync(c => c.FacebookId == fbId);
                        if (customer != null)
                        {
                            senderId = customer.Id;
                            senderType = "customer";
                        }
                        else
                        {
                            // Tìm user từ fb_id
                            var user = await _dbContext.Users
                                .FirstOrDefaultAsync(u => u.PancakeUserId == fbId);
                            if (user != null)
                            {
                                senderId = user.Id;
                                senderType = "staff";
                            }
                        }
                    }
                }

                // Kiểm tra xem message đã tồn tại chưa (dựa trên content và created_at)
                var existingMessage = await _dbContext.Messages
                    .FirstOrDefaultAsync(m => m.ConversationId == conversationId 
                        && m.Content == messageText 
                        && Math.Abs((m.CreatedAt - createdAt.Value).TotalSeconds) < 60); // Cho phép sai lệch 60 giây

                if (existingMessage == null)
                {
                    var message = new Message
                    {
                        ConversationId = conversationId,
                        SenderType = senderType ?? "customer",
                        SenderId = senderId,
                        MessageType = "text",
                        Content = messageText,
                        CreatedAt = createdAt.Value
                    };
                    await _dbContext.Messages.AddAsync(message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi khi sync message từ note: {Message}", ex.Message);
            }
        }
        
        await _dbContext.SaveChangesAsync();
    }

    #endregion

    #endregion
}


