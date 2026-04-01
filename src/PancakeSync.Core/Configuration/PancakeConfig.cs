namespace PancakeSync.Core.Configuration;

/// <summary>
/// Configuration cho Pancake API
/// </summary>
public class PancakeConfig
{
    public string ApiBaseUrl { get; set; } = "https://pos.pages.fm/api/v1";
    public string ShopId { get; set; } = string.Empty; // Mã shop (ví dụ: 1546758)
    public string ApiKey { get; set; } = string.Empty;
    public bool ApiKeyInQuery { get; set; } = true; // true = gửi qua query parameter, false = gửi qua header
    public string ApiKeyHeaderName { get; set; } = "X-API-Key"; // Chỉ dùng khi ApiKeyInQuery = false
    public int PageSize { get; set; } = 1000; // Tăng lên 1000 để sync nhanh hơn (tối đa theo API)
    public int MaxRetries { get; set; } = 3;
    public int RetryDelaySeconds { get; set; } = 5;
}

/// <summary>
/// Configuration cho Database
/// </summary>
public class DatabaseConfig
{
    public string Provider { get; set; } = "PostgreSQL"; // PostgreSQL, SqlServer
    public string ConnectionString { get; set; } = string.Empty;
}

/// <summary>
/// Configuration cho Sync Service
/// </summary>
public class SyncConfig
{
    public bool SyncOrders { get; set; } = true;
    public bool SyncCustomers { get; set; } = true;
    public bool SyncProducts { get; set; } = true;
    public int InitialSyncDays { get; set; } = 30; // Số ngày kéo về khi sync lần đầu
}

