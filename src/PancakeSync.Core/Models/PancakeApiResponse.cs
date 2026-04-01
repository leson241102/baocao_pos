using System.Text.Json.Serialization;

namespace PancakeSync.Core.Models;

/// <summary>
/// Model cho response từ Pancake API (có pagination)
/// </summary>
public class PancakeApiResponse<T>
{
    [JsonPropertyName("data")]
    public List<T>? Data { get; set; }

    [JsonPropertyName("meta")]
    public PancakePaginationMeta? Meta { get; set; }

    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    // Hỗ trợ pagination ở root level (một số API trả về như vậy)
    [JsonPropertyName("page_number")]
    public int PageNumber { get; set; }

    [JsonPropertyName("page_size")]
    public int PageSize { get; set; }

    [JsonPropertyName("total_entries")]
    public int TotalEntries { get; set; }

    [JsonPropertyName("total_pages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("current_page")]
    public int CurrentPage { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    /// <summary>
    /// Lấy Meta từ root level nếu Meta null
    /// </summary>
    public PancakePaginationMeta GetMeta()
    {
        if (Meta != null)
            return Meta;

        // Tạo Meta từ root level properties
        return new PancakePaginationMeta
        {
            PageNumber = PageNumber > 0 ? PageNumber : CurrentPage,
            CurrentPage = CurrentPage > 0 ? CurrentPage : PageNumber,
            PageSize = PageSize,
            PerPage = PageSize,
            TotalEntries = TotalEntries > 0 ? TotalEntries : Total,
            Total = Total > 0 ? Total : TotalEntries,
            TotalPages = TotalPages
        };
    }
}

public class PancakePaginationMeta
{
    [JsonPropertyName("current_page")]
    public int CurrentPage { get; set; }

    [JsonPropertyName("page_number")]
    public int PageNumber { get; set; }

    [JsonPropertyName("per_page")]
    public int PerPage { get; set; }

    [JsonPropertyName("page_size")]
    public int PageSize { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("total_entries")]
    public int TotalEntries { get; set; }

    [JsonPropertyName("total_pages")]
    public int TotalPages { get; set; }

    /// <summary>
    /// Lấy page number hiện tại (ưu tiên page_number, sau đó current_page)
    /// </summary>
    public int GetCurrentPageNumber() => PageNumber > 0 ? PageNumber : CurrentPage;
}

