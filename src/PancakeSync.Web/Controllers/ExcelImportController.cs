using Microsoft.AspNetCore.Mvc;
using PancakeSync.Core.Interfaces;

namespace PancakeSync.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExcelImportController : ControllerBase
{
    private readonly IExcelImportService _excelImportService;
    private readonly ILogger<ExcelImportController> _logger;

    public ExcelImportController(
        IExcelImportService excelImportService,
        ILogger<ExcelImportController> logger)
    {
        _excelImportService = excelImportService;
        _logger = logger;
    }

    /// <summary>
    /// Upload và import file Excel vào database
    /// </summary>
    /// <param name="file">File Excel (.xlsx)</param>
    /// <returns>Kết quả import</returns>
    [HttpPost("upload")]
    public async Task<IActionResult> UploadExcel(IFormFile file)
    {
        try
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new { Error = "Vui lòng chọn file Excel để upload" });
            }

            // Kiểm tra định dạng file
            var allowedExtensions = new[] { ".xlsx", ".xls" };
            var fileExtension = Path.GetExtension(file.FileName).ToLower();
            
            if (!allowedExtensions.Contains(fileExtension))
            {
                return BadRequest(new { Error = "Chỉ chấp nhận file Excel (.xlsx, .xls)" });
            }

            // Kiểm tra kích thước file (tối đa 50MB)
            const long maxFileSize = 50 * 1024 * 1024; // 50MB
            if (file.Length > maxFileSize)
            {
                return BadRequest(new { Error = "File quá lớn. Kích thước tối đa: 50MB" });
            }

            _logger.LogInformation("📤 Bắt đầu import file Excel: {FileName} ({Size} bytes)", 
                file.FileName, file.Length);

            using var stream = file.OpenReadStream();
            var result = await _excelImportService.ImportFromExcelAsync(stream);

            _logger.LogInformation("✅ Hoàn thành import: {SuccessRows}/{TotalRows} thành công, {ErrorRows} lỗi", 
                result.SuccessRows, result.TotalRows, result.ErrorRows);

            return Ok(new
            {
                Message = "Import thành công",
                TotalRows = result.TotalRows,
                SuccessRows = result.SuccessRows,
                ErrorRows = result.ErrorRows,
                Errors = result.Errors,
                Warnings = result.Warnings
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi import Excel: {Message}", ex.Message);
            return StatusCode(500, new { Error = "Lỗi khi import Excel", Message = ex.Message });
        }
    }

    /// <summary>
    /// Download template Excel mẫu
    /// </summary>
    [HttpGet("template")]
    public IActionResult DownloadTemplate()
    {
        try
        {
            // Tạo file Excel template
            using var workbook = new ClosedXML.Excel.XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Orders");

            // Header row
            var headers = new[]
            {
                "pancake_order_id", "order_code", "status", "status_name", "sub_status",
                "total_amount", "shipping_fee", "discount", "cod_amount", "money_to_collect",
                "display_id", "custom_id", "system_id", "order_currency", "total_quantity",
                "tax", "fee_marketplace", "order_sources", "order_sources_name", "account_name",
                "inserted_at", "created_at", "updated_at", "paid_at", "picked_up_at", "last_update_status_at",
                "customer_phone", "customer_full_name", "customer_email", "customer_facebook_id", "customer_address",
                "user_full_name", "user_email",
                "old_status", "new_status", "status_changed_at", "status_note"
            };

            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cell(1, i + 1).Value = headers[i];
                worksheet.Cell(1, i + 1).Style.Font.Bold = true;
                worksheet.Cell(1, i + 1).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.LightGray;
            }

            // Thêm dòng mẫu (có order_code)
            worksheet.Cell(2, 1).Value = "ORDER123456";
            worksheet.Cell(2, 2).Value = "SN-123456";
            worksheet.Cell(2, 3).Value = "1";
            worksheet.Cell(2, 4).Value = "Đã xác nhận";
            worksheet.Cell(2, 6).Value = 1000000;
            worksheet.Cell(2, 7).Value = 50000;
            worksheet.Cell(2, 21).Value = DateTime.Now;
            worksheet.Cell(2, 22).Value = DateTime.Now;
            worksheet.Cell(2, 27).Value = "0901234567";
            worksheet.Cell(2, 28).Value = "Nguyễn Văn A";
            worksheet.Cell(2, 32).Value = "Nhân viên CSKH";
            worksheet.Cell(2, 34).Value = "1";
            worksheet.Cell(2, 35).Value = DateTime.Now;

            // Auto-fit columns
            worksheet.Columns().AdjustToContents();

            using var memoryStream = new MemoryStream();
            workbook.SaveAs(memoryStream);
            memoryStream.Position = 0;

            return File(memoryStream.ToArray(), 
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                "Template_Import_Orders.xlsx");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tạo template Excel: {Message}", ex.Message);
            return StatusCode(500, new { Error = "Lỗi khi tạo template", Message = ex.Message });
        }
    }
}

