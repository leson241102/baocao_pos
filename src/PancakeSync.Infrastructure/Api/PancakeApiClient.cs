using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Core.Models;

namespace PancakeSync.Infrastructure.Api;

/// <summary>
/// Client để gọi Pancake API
/// </summary>
public class PancakeApiClient : IPancakeApiClient
{
    private readonly HttpClient _httpClient;
    private readonly PancakeConfig _config;
    private readonly ILogger<PancakeApiClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    public PancakeApiClient(HttpClient httpClient, PancakeConfig config, ILogger<PancakeApiClient> logger)
    {
        _httpClient = httpClient;
        _config = config;
        _logger = logger;

        // Setup HTTP Client
        // Đảm bảo BaseAddress có trailing slash
        var baseUrl = _config.ApiBaseUrl.TrimEnd('/');
        _httpClient.BaseAddress = new Uri(baseUrl + "/");
        
        // Setup API Key authentication
        if (_config.ApiKeyInQuery)
        {
            // API Key sẽ được gửi qua query parameter, không cần set header
        }
        else
        {
            // Nếu dùng Bearer trong Authorization header
            if (_config.ApiKeyHeaderName.Equals("Bearer", StringComparison.OrdinalIgnoreCase) ||
                _config.ApiKeyHeaderName.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", _config.ApiKey);
            }
            else
            {
                // Dùng custom header (ví dụ: X-API-Key, api-key)
                _httpClient.DefaultRequestHeaders.Add(_config.ApiKeyHeaderName, _config.ApiKey);
            }
        }
        
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));

        // Setup JSON options
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
        };
    }

    public async Task<PancakeApiResponse<PancakeOrder>> GetOrdersAsync(
        int page = 1,
        int limit = 50,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        DateTime? updatedSince = null,
        DateTime? insertedAtFrom = null,
        DateTime? insertedAtTo = null,
        string? orderSourceName = null,
        int? status = null,
        object? updateStatus = null, // Có thể là int (status ID) hoặc string ("inserted_at")
        string? editorId = null,
        bool? esOnly = null,
        bool? extraFieldsAll = null)
    {
        var queryParams = BuildQueryParams(page, limit, fromDate, toDate, updatedSince, insertedAtFrom, insertedAtTo, orderSourceName, status, updateStatus, editorId, esOnly, extraFieldsAll);
        // Dùng endpoint /orders/get_orders như Postman (POST method)
        var url = $"shops/{_config.ShopId}/orders/get_orders{queryParams}";
        
        // Log URL với filter để debug
        var filterInfo = new List<string>();
        if (insertedAtFrom.HasValue && insertedAtTo.HasValue)
        {
            filterInfo.Add($"inserted_at: {insertedAtFrom.Value:yyyy-MM-dd} - {insertedAtTo.Value:yyyy-MM-dd}");
        }
        if (fromDate.HasValue && toDate.HasValue)
        {
            filterInfo.Add($"from_date/to_date: {fromDate.Value:yyyy-MM-dd} - {toDate.Value:yyyy-MM-dd}");
        }
        if (!string.IsNullOrEmpty(orderSourceName))
        {
            filterInfo.Add($"order_sources_name: {orderSourceName}");
        }
        if (status.HasValue)
        {
            filterInfo.Add($"status: {status.Value}");
        }
        
        // Log URL đầy đủ để debug (chỉ log lần đầu tiên để không spam)
        if (page == 1)
        {
            var fullUrl = _httpClient.BaseAddress + url.TrimStart('/');
            _logger.LogInformation("🔍 Gọi API với filters: {Filters}", string.Join(", ", filterInfo));
            _logger.LogInformation("🔗 URL (trang 1): {Url}", fullUrl);
        }
        
        // Dùng POST method như Postman
        return await PostAsync<PancakeOrder>(url);
    }

    public async Task<PancakeApiResponse<PancakeCustomer>> GetCustomersAsync(
        int page = 1,
        int limit = 50,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        DateTime? updatedSince = null)
    {
        var queryParams = BuildQueryParams(page, limit, fromDate, toDate, updatedSince);
        var url = $"shops/{_config.ShopId}/customers{queryParams}";
        
        return await GetAsync<PancakeCustomer>(url);
    }

    public async Task<PancakeApiResponse<PancakeProduct>> GetProductsAsync(
        int page = 1,
        int limit = 50,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        DateTime? updatedSince = null)
    {
        var queryParams = BuildQueryParams(page, limit, fromDate, toDate, updatedSince);
        var url = $"shops/{_config.ShopId}/products{queryParams}";
        
        return await GetAsync<PancakeProduct>(url);
    }

    private string BuildQueryParams(
        int page,
        int limit,
        DateTime? fromDate,
        DateTime? toDate,
        DateTime? updatedSince,
        DateTime? insertedAtFrom = null,
        DateTime? insertedAtTo = null,
        string? orderSourceName = null,
        int? status = null,
        object? updateStatus = null, // Có thể là int (status ID) hoặc string ("inserted_at")
        string? editorId = null,
        bool? esOnly = null,
        bool? extraFieldsAll = null)
    {
        var queryParams = new List<string>();

        // Thêm authentication vào query parameter
        // Hỗ trợ cả api_key và access_token (như link API người dùng gửi)
        if (_config.ApiKeyInQuery)
        {
            // Kiểm tra xem ApiKey có phải là access_token format không (JWT token thường dài hơn)
            // Nếu ApiKey dài hơn 50 ký tự, có thể là access_token
            if (_config.ApiKey.Length > 50 || _config.ApiKey.Contains("."))
            {
                // Dùng access_token như link API người dùng gửi
                queryParams.Add($"access_token={Uri.EscapeDataString(_config.ApiKey)}");
            }
            else
            {
                // Dùng api_key cho backward compatibility
                queryParams.Add($"api_key={Uri.EscapeDataString(_config.ApiKey)}");
            }
        }

        queryParams.Add($"page={page}");
        queryParams.Add($"page_size={limit}"); // Dùng page_size như URL người dùng gửi
        // KHÔNG thêm limit parameter vì URL người dùng không có
        
        // Thêm option_sort=inserted_at_desc (giống URL mẫu)
        queryParams.Add($"option_sort=inserted_at_desc");

        // Sử dụng Unix timestamp (seconds) để filter theo inserted_at - giống như POS Pancake
        // POS Pancake dùng: startDateTime=1769878800&endDateTime=1770137999 (Unix timestamp)
        // Và timeRange[]=2025-10-10T00:00:00.000Z&timeRange[]=2025-10-10T23:59:59.999Z (ISO format)
        // QUAN TRỌNG: startDateTime/endDateTime phải dùng timezone UTC+7 (Việt Nam), không phải UTC!
        // timeRange[] thì dùng UTC (ISO format với Z)
        if (insertedAtFrom.HasValue && insertedAtTo.HasValue)
        {
            // Lấy date từ input (giả sử là local time UTC+7)
            // Người dùng muốn: 00:00 01/10/2025 - 23:59 31/12/2025 (UTC+7)
            var fromDateLocal = insertedAtFrom.Value.Date; // 2025-10-01 00:00:00 (local UTC+7)
            var toDateLocal = insertedAtTo.Value.Date.AddDays(1).AddSeconds(-1); // 2025-12-31 23:59:59 (local UTC+7)
            
            // Convert local time (UTC+7) sang UTC để tính Unix timestamp
            // QUAN TRỌNG: Local 00:00:00 UTC+7 = UTC 17:00:00 (ngày hôm trước!)
            // Ví dụ: 2025-10-01 00:00:00 UTC+7 = 2025-09-30 17:00:00 UTC (trừ 7 giờ)
            // Ví dụ: 2025-12-31 23:59:59 UTC+7 = 2025-12-31 16:59:59 UTC (trừ 7 giờ)
            var fromDateUtc = new DateTime(fromDateLocal.Year, fromDateLocal.Month, fromDateLocal.Day, 0, 0, 0, DateTimeKind.Unspecified)
                .AddHours(-7) // Trừ 7 giờ để có UTC
                .ToUniversalTime();
            var toDateUtc = new DateTime(toDateLocal.Year, toDateLocal.Month, toDateLocal.Day, 23, 59, 59, 999, DateTimeKind.Unspecified)
                .AddHours(-7) // Trừ 7 giờ để có UTC
                .ToUniversalTime();
            
            // Convert sang Unix timestamp (seconds) - từ UTC
            var fromTimestamp = new DateTimeOffset(fromDateUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            var toTimestamp = new DateTimeOffset(toDateUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            
            // Thêm startDateTime/endDateTime (Unix timestamp)
            queryParams.Add($"startDateTime={fromTimestamp}");
            queryParams.Add($"endDateTime={toTimestamp}");
            
            // Thêm timeRange[] (ISO format với UTC, có dấu ngoặc kép) - giống như POS Pancake
            // Format: timeRange[]=%222025-09-30T17:00:00.000Z%22 (dấu ngoặc kép được encode thành %22)
            var fromTimeRange = $"\"{fromDateUtc:yyyy-MM-ddTHH:mm:ss.fffZ}\"";
            var toTimeRange = $"\"{toDateUtc:yyyy-MM-ddTHH:mm:ss.fffZ}\"";
            queryParams.Add($"timeRange[]={Uri.EscapeDataString(fromTimeRange)}");
            queryParams.Add($"timeRange[]={Uri.EscapeDataString(toTimeRange)}");
            
            _logger.LogInformation("🔍 Dùng Unix timestamp filter: startDateTime={FromTs} (Local UTC+7: {FromDateLocal} = UTC: {FromDateUtc}), endDateTime={ToTs} (Local UTC+7: {ToDateLocal} = UTC: {ToDateUtc})", 
                fromTimestamp, fromDateLocal.ToString("yyyy-MM-dd HH:mm:ss"), fromDateUtc.ToString("yyyy-MM-dd HH:mm:ss UTC"),
                toTimestamp, toDateLocal.ToString("yyyy-MM-dd HH:mm:ss"), toDateUtc.ToString("yyyy-MM-dd HH:mm:ss UTC"));
        }
        else if (fromDate.HasValue && toDate.HasValue)
        {
            // Lấy date từ input (giả sử là local time UTC+7)
            var fromDateLocal = fromDate.Value.Date;
            var toDateLocal = toDate.Value.Date.AddDays(1).AddSeconds(-1);
            
            // Convert local time (UTC+7) sang UTC để tính Unix timestamp
            // QUAN TRỌNG: Local 00:00:00 UTC+7 = UTC 17:00:00 (ngày hôm trước!)
            // Ví dụ: 2025-08-31 00:00:00 UTC+7 = 2025-08-30 17:00:00 UTC (trừ 7 giờ)
            var fromDateUtc = new DateTime(fromDateLocal.Year, fromDateLocal.Month, fromDateLocal.Day, 0, 0, 0, DateTimeKind.Unspecified)
                .AddHours(-7) // Trừ 7 giờ để có UTC
                .ToUniversalTime();
            var toDateUtc = new DateTime(toDateLocal.Year, toDateLocal.Month, toDateLocal.Day, 23, 59, 59, 999, DateTimeKind.Unspecified)
                .AddHours(-7) // Trừ 7 giờ để có UTC
                .ToUniversalTime();
            
            // Convert sang Unix timestamp (seconds) - từ UTC
            var fromTimestamp = new DateTimeOffset(fromDateUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            var toTimestamp = new DateTimeOffset(toDateUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            
            // Thêm startDateTime/endDateTime (Unix timestamp)
            queryParams.Add($"startDateTime={fromTimestamp}");
            queryParams.Add($"endDateTime={toTimestamp}");
            
            // Thêm timeRange[] (ISO format với UTC, có dấu ngoặc kép)
            var fromTimeRange = $"\"{fromDateUtc:yyyy-MM-ddTHH:mm:ss.fffZ}\"";
            var toTimeRange = $"\"{toDateUtc:yyyy-MM-ddTHH:mm:ss.fffZ}\"";
            queryParams.Add($"timeRange[]={Uri.EscapeDataString(fromTimeRange)}");
            queryParams.Add($"timeRange[]={Uri.EscapeDataString(toTimeRange)}");
            
            // Fallback về from_date/to_date với date string
            queryParams.Add($"from_date={fromDateLocal:yyyy-MM-dd}");
            queryParams.Add($"to_date={toDateLocal:yyyy-MM-dd}");
        }
        else
        {
            // Nếu chỉ có một trong hai
            if (fromDate.HasValue)
            {
                var fromDateLocal = fromDate.Value.Date;
                var utcOffset = TimeSpan.FromHours(7);
                var fromDateUtc = fromDateLocal - utcOffset;
                var fromTimestamp = new DateTimeOffset(fromDateUtc, TimeSpan.Zero).ToUnixTimeSeconds();
                queryParams.Add($"startDateTime={fromTimestamp}");
                var fromDateUtcForTimeRange = fromDateLocal.ToUniversalTime();
                var fromTimeRange = $"\"{fromDateUtcForTimeRange:yyyy-MM-ddTHH:mm:ss.fffZ}\"";
                queryParams.Add($"timeRange[]={Uri.EscapeDataString(fromTimeRange)}");
                queryParams.Add($"from_date={fromDateLocal:yyyy-MM-dd}");
            }

            if (toDate.HasValue)
            {
                var toDateLocal = toDate.Value.Date.AddDays(1).AddSeconds(-1);
                var utcOffset = TimeSpan.FromHours(7);
                var toDateUtc = toDateLocal - utcOffset;
                var toTimestamp = new DateTimeOffset(toDateUtc, TimeSpan.Zero).ToUnixTimeSeconds();
                queryParams.Add($"endDateTime={toTimestamp}");
                var toDateUtcForTimeRange = toDateLocal.ToUniversalTime();
                var toTimeRange = $"\"{toDateUtcForTimeRange:yyyy-MM-ddTHH:mm:ss.fffZ}\"";
                queryParams.Add($"timeRange[]={Uri.EscapeDataString(toTimeRange)}");
                queryParams.Add($"to_date={toDateLocal:yyyy-MM-dd}");
            }
        }

        if (updatedSince.HasValue)
        {
            // Format ISO 8601 cho updated_at
            queryParams.Add($"updated_at={Uri.EscapeDataString(updatedSince.Value.ToString("yyyy-MM-ddTHH:mm:ssZ"))}");
        }

        // Filter theo order_sources (nguồn đơn) - POS dùng order_sources[]=-8 cho Zalo
        // Thay vì order_sources_name=Zalo, dùng order_sources[]=-8 như POS
        if (!string.IsNullOrEmpty(orderSourceName))
        {
            // Zalo có ID = -8 trong POS
            if (orderSourceName.Equals("Zalo", StringComparison.OrdinalIgnoreCase))
            {
                queryParams.Add($"order_sources[]=-8");
                _logger.LogInformation("🔍 Filter theo order_sources[]=-8 (Zalo) - như POS");
            }
            else
            {
                // Fallback: dùng order_sources_name cho các nguồn khác
                queryParams.Add($"order_sources_name={Uri.EscapeDataString(orderSourceName)}");
                _logger.LogInformation("🔍 Filter theo order_sources_name: {OrderSourceName}", orderSourceName);
            }
        }

        // Filter theo status (trạng thái đơn) - ví dụ: 3 = "Đã nhận", -1 = tất cả, -2 = tất cả (khác)
        if (status.HasValue)
        {
            queryParams.Add($"status={status.Value}");
            _logger.LogInformation("🔍 Filter theo status: {Status}", status.Value);
        }
        else
        {
            // Mặc định dùng status=-1 (giống Postman)
            queryParams.Add($"status=-1");
        }

        // Filter theo updateStatus (status đã được cập nhật) - ví dụ: 1 = "Đã xác nhận", "inserted_at" = filter theo ngày tạo
        if (updateStatus != null)
        {
            var updateStatusValue = updateStatus is string str ? str : updateStatus.ToString();
            queryParams.Add($"updateStatus={Uri.EscapeDataString(updateStatusValue ?? "")}");
            _logger.LogInformation("🔍 Filter theo updateStatus: {UpdateStatus}", updateStatusValue);
        }

        // Filter theo editorId - ví dụ: "none"
        if (!string.IsNullOrEmpty(editorId))
        {
            queryParams.Add($"editorId={Uri.EscapeDataString(editorId)}");
            _logger.LogInformation("🔍 Filter theo editorId: {EditorId}", editorId);
        }
        else
        {
            // Mặc định dùng editorId=none (giống URL mẫu)
            queryParams.Add($"editorId=none");
        }

        // Filter theo es_only - ví dụ: true
        if (esOnly.HasValue)
        {
            queryParams.Add($"es_only={esOnly.Value.ToString().ToLower()}");
            _logger.LogInformation("🔍 Filter theo es_only: {EsOnly}", esOnly.Value);
        }
        else
        {
            // Mặc định dùng es_only=true (giống URL mẫu)
            queryParams.Add($"es_only=true");
        }

        // Filter theo extra_fields[]=all - để lấy tất cả fields
        if (extraFieldsAll.HasValue && extraFieldsAll.Value)
        {
            queryParams.Add($"extra_fields[]=all");
            _logger.LogInformation("🔍 Thêm extra_fields[]=all để lấy tất cả fields");
        }
        else if (!extraFieldsAll.HasValue)
        {
            // Mặc định thêm extra_fields[]=all (giống URL mẫu)
            queryParams.Add($"extra_fields[]=all");
        }

        // Thêm tất cả các is_filter_* parameters như Postman
        queryParams.Add($"is_filter_tag_by_or=true");
        queryParams.Add($"is_filter_order_tag_by_or=true");
        queryParams.Add($"is_filter_product_by_or=true");
        queryParams.Add($"is_filter_multiple_source=false");
        queryParams.Add($"is_filter_exclude_partner=false");
        queryParams.Add($"is_filter_multiple_field_address=false");
        queryParams.Add($"is_filter_exclude_product_tag=false");
        queryParams.Add($"is_filter_attributes_by_or=true");
        queryParams.Add($"is_filter_multiple_partner=false");
        queryParams.Add($"is_filter_customer_tag_by_or=true");
        queryParams.Add($"is_filter_exclude_customer_tag=false");
        queryParams.Add($"is_filter_multiple_employee=false");
        queryParams.Add($"is_filter_conversation_tag_by_or=true");
        queryParams.Add($"is_filter_exclude_conversation_tag=false");
        queryParams.Add($"is_filter_multiple_promotion=false");
        queryParams.Add($"is_filter_exclude=false");

        return "?" + string.Join("&", queryParams);
    }

    private async Task<PancakeApiResponse<T>> GetAsync<T>(string url)
    {
        int retryCount = 0;
        Exception? lastException = null;

        while (retryCount <= _config.MaxRetries)
        {
            try
            {
                var fullUrl = _httpClient.BaseAddress + url.TrimStart('/');
                _logger.LogInformation("Calling Pancake API (GET): {FullUrl}", fullUrl);

                var response = await _httpClient.GetAsync(url);
                var content = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    // Log một phần content nếu quá dài
                    var contentPreview = content.Length > 500 ? content.Substring(0, 500) + "..." : content;
                    _logger.LogError("Pancake API error: {StatusCode} - {Content}", 
                        response.StatusCode, contentPreview);

                    if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    {
                        throw new UnauthorizedAccessException("API Key không hợp lệ hoặc không có quyền truy cập");
                    }

                    if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        _logger.LogWarning("Rate limit hit, retrying after delay...");
                        await Task.Delay(TimeSpan.FromSeconds(_config.RetryDelaySeconds));
                        retryCount++;
                        continue;
                    }

                    response.EnsureSuccessStatusCode();
                }

                var result = JsonSerializer.Deserialize<PancakeApiResponse<T>>(content, _jsonOptions);
                
                if (result == null)
                {
                    throw new InvalidOperationException("Không thể parse response từ Pancake API");
                }

                // Log thông tin pagination (chỉ log chi tiết ở trang 1)
                var meta = result.GetMeta();
                if (meta != null && (meta.TotalPages > 0 || meta.TotalEntries > 0 || meta.Total > 0))
                {
                    // Lấy page number từ URL
                    var urlParts = url.Split('?');
                    var queryString = urlParts.Length > 1 ? urlParts[1] : "";
                    var pageMatch = System.Text.RegularExpressions.Regex.Match(queryString, @"[&?]page=(\d+)");
                    var currentPage = pageMatch.Success ? int.Parse(pageMatch.Groups[1].Value) : 1;
                    
                    if (currentPage == 1)
                    {
                        _logger.LogInformation("✅ API Response (trang 1): total_entries={TotalEntries}, total_pages={TotalPages}, records_trang_1={Count}",
                            meta.TotalEntries > 0 ? meta.TotalEntries : meta.Total,
                            meta.TotalPages, result.Data?.Count ?? 0);
                    }
                }

                return result;
            }
            catch (HttpRequestException ex)
            {
                lastException = ex;
                _logger.LogWarning(ex, "Network error occurred, retry {Retry}/{MaxRetries}",
                    retryCount, _config.MaxRetries);

                if (retryCount < _config.MaxRetries)
                {
                    await Task.Delay(TimeSpan.FromSeconds(_config.RetryDelaySeconds));
                    retryCount++;
                }
                else
                {
                    throw;
                }
            }
            catch (TaskCanceledException ex)
            {
                lastException = ex;
                _logger.LogWarning(ex, "Request timeout, retry {Retry}/{MaxRetries}",
                    retryCount, _config.MaxRetries);

                if (retryCount < _config.MaxRetries)
                {
                    await Task.Delay(TimeSpan.FromSeconds(_config.RetryDelaySeconds));
                    retryCount++;
                }
                else
                {
                    throw;
                }
            }
        }

        throw lastException ?? new Exception("Unknown error occurred");
    }

    private async Task<PancakeApiResponse<T>> PostAsync<T>(string url)
    {
        int retryCount = 0;
        Exception? lastException = null;

        while (retryCount <= _config.MaxRetries)
        {
            try
            {
                // Chỉ log URL ở trang 1 để không spam
                var urlParts = url.Split('?');
                var queryString = urlParts.Length > 1 ? urlParts[1] : "";
                var pageMatch = System.Text.RegularExpressions.Regex.Match(queryString, @"[&?]page=(\d+)");
                var currentPage = pageMatch.Success ? int.Parse(pageMatch.Groups[1].Value) : 1;
                
                if (currentPage == 1)
                {
                    var fullUrl = _httpClient.BaseAddress + url.TrimStart('/');
                    _logger.LogInformation("Calling Pancake API (POST): {FullUrl}", fullUrl);
                }

                // Dùng POST method như Postman, không có body (tất cả parameters trong query string)
                var response = await _httpClient.PostAsync(url, null);
                var content = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    // Log một phần content nếu quá dài
                    var contentPreview = content.Length > 500 ? content.Substring(0, 500) + "..." : content;
                    _logger.LogError("Pancake API error: {StatusCode} - {Content}", 
                        response.StatusCode, contentPreview);

                    if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    {
                        throw new UnauthorizedAccessException("API Key không hợp lệ hoặc không có quyền truy cập");
                    }

                    if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    {
                        _logger.LogWarning("Rate limit hit, retrying after delay...");
                        await Task.Delay(TimeSpan.FromSeconds(_config.RetryDelaySeconds));
                        retryCount++;
                        continue;
                    }

                    response.EnsureSuccessStatusCode();
                }

                var result = JsonSerializer.Deserialize<PancakeApiResponse<T>>(content, _jsonOptions);
                
                if (result == null)
                {
                    throw new InvalidOperationException("Không thể parse response từ Pancake API");
                }

                // Log thông tin pagination (chỉ log chi tiết ở trang 1)
                // Tái sử dụng các biến đã khai báo ở trên (urlParts, queryString, pageMatch, currentPage)
                var meta = result.GetMeta();
                if (meta != null && (meta.TotalPages > 0 || meta.TotalEntries > 0 || meta.Total > 0))
                {
                    if (currentPage == 1)
                    {
                        _logger.LogInformation("✅ API Response (trang 1): total_entries={TotalEntries}, total_pages={TotalPages}, records_trang_1={Count}",
                            meta.TotalEntries > 0 ? meta.TotalEntries : meta.Total,
                            meta.TotalPages, result.Data?.Count ?? 0);
                    }
                }

                return result;
            }
            catch (HttpRequestException ex)
            {
                lastException = ex;
                _logger.LogWarning(ex, "Network error occurred, retry {Retry}/{MaxRetries}",
                    retryCount, _config.MaxRetries);

                if (retryCount < _config.MaxRetries)
                {
                    await Task.Delay(TimeSpan.FromSeconds(_config.RetryDelaySeconds));
                    retryCount++;
                }
                else
                {
                    throw;
                }
            }
            catch (TaskCanceledException ex)
            {
                lastException = ex;
                _logger.LogWarning(ex, "Request timeout, retry {Retry}/{MaxRetries}",
                    retryCount, _config.MaxRetries);

                if (retryCount < _config.MaxRetries)
                {
                    await Task.Delay(TimeSpan.FromSeconds(_config.RetryDelaySeconds));
                    retryCount++;
                }
                else
                {
                    throw;
                }
            }
        }

        throw lastException ?? new Exception("Unknown error occurred");
    }
}

