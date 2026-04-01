using PancakeSync.Core.Models;

namespace PancakeSync.Core.Interfaces;

/// <summary>
/// Interface cho Pancake API Client
/// </summary>
public interface IPancakeApiClient
{
    Task<PancakeApiResponse<PancakeOrder>> GetOrdersAsync(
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
        bool? extraFieldsAll = null);
    Task<PancakeApiResponse<PancakeCustomer>> GetCustomersAsync(int page = 1, int limit = 50, DateTime? fromDate = null, DateTime? toDate = null, DateTime? updatedSince = null);
    Task<PancakeApiResponse<PancakeProduct>> GetProductsAsync(int page = 1, int limit = 50, DateTime? fromDate = null, DateTime? toDate = null, DateTime? updatedSince = null);
}

