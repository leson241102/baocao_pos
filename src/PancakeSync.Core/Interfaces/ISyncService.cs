namespace PancakeSync.Core.Interfaces;

/// <summary>
/// Interface cho Sync Service
/// </summary>
public interface ISyncService
{
    Task SyncOrdersAsync(bool isInitialSync = false, int? days = null, DateTime? fromDate = null, DateTime? toDate = null, bool onlyZalo = false, bool onlyReceivedStatus = false);
    Task SyncCustomersAsync(bool isInitialSync = false, int? days = null, bool lastMonthOnly = false, DateTime? fromDate = null, DateTime? toDate = null);
    Task SyncProductsAsync(bool isInitialSync = false, int? days = null);
    Task SyncAllAsync(bool isInitialSync = false, int? days = null, DateTime? fromDate = null, DateTime? toDate = null);
}

