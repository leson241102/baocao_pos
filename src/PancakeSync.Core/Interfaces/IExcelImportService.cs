namespace PancakeSync.Core.Interfaces;

/// <summary>
/// Service để import dữ liệu từ Excel vào database
/// </summary>
public interface IExcelImportService
{
    /// <summary>
    /// Import dữ liệu từ Excel file
    /// </summary>
    /// <param name="fileStream">Stream của file Excel</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Kết quả import: số dòng thành công, số dòng lỗi, danh sách lỗi</returns>
    Task<ExcelImportResult> ImportFromExcelAsync(Stream fileStream, CancellationToken cancellationToken = default);
}

/// <summary>
/// Kết quả import Excel
/// </summary>
public class ExcelImportResult
{
    public int TotalRows { get; set; }
    public int SuccessRows { get; set; }
    public int ErrorRows { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

