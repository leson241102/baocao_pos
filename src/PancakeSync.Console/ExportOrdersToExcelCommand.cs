using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Entities;
using PancakeSync.Infrastructure.Data;
using ClosedXML.Excel;

namespace PancakeSync.Console;

/// <summary>
/// Command để xuất danh sách orders ra file Excel
/// </summary>
public class ExportOrdersToExcelCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();

        var services = new ServiceCollection();

        // Configuration
        var dbConfig = configuration.GetSection("Database").Get<PancakeSync.Core.Configuration.DatabaseConfig>() 
            ?? throw new InvalidOperationException("Database configuration is required");

        services.AddSingleton(dbConfig);

        // Logging
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        // Database
        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<ExportOrdersToExcelCommand>>();
        var dbContext = serviceProvider.GetRequiredService<SyncDbContext>();

        try
        {
            logger.LogInformation("");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("📊 XUẤT DANH SÁCH ORDERS RA FILE EXCEL");
            logger.LogInformation("═══════════════════════════════════════════════════════");
            logger.LogInformation("");

            // Lấy tất cả orders từ database
            logger.LogInformation("Đang lấy dữ liệu từ database...");
            var orders = await dbContext.OrdersSimple
                .OrderBy(o => o.DisplayId)
                .Select(o => new
                {
                    o.Id,
                    o.PancakeOrderId,
                    o.OrderCode,
                    o.DisplayId,
                    o.Status,
                    o.StatusName,
                    o.TotalAmount,
                    o.CreatedAt,
                    o.InsertedAt,
                    o.UpdatedAt
                })
                .ToListAsync();

            logger.LogInformation("Đã lấy được {Count} orders từ database", orders.Count);

            if (orders.Count == 0)
            {
                logger.LogWarning("⚠️  Không có dữ liệu để xuất!");
                return;
            }

            // Tạo file Excel
            logger.LogInformation("Đang tạo file Excel...");
            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Orders");

            // Header row
            var headers = new[]
            {
                "STT",
                "ID (Database)",
                "Pancake Order ID",
                "Display ID",
                "Order Code",
                "Status",
                "Status Name",
                "Total Amount",
                "Created At",
                "Inserted At",
                "Updated At"
            };

            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cell(1, i + 1).Value = headers[i];
                worksheet.Cell(1, i + 1).Style.Font.Bold = true;
                worksheet.Cell(1, i + 1).Style.Fill.BackgroundColor = XLColor.LightGray;
            }

            // Data rows
            int row = 2;
            int stt = 1;
            foreach (var order in orders)
            {
                worksheet.Cell(row, 1).Value = stt++;
                worksheet.Cell(row, 2).Value = order.Id.ToString();
                worksheet.Cell(row, 3).Value = order.PancakeOrderId;
                worksheet.Cell(row, 4).Value = order.DisplayId;
                worksheet.Cell(row, 5).Value = order.OrderCode ?? order.Id.ToString();
                worksheet.Cell(row, 6).Value = order.Status;
                worksheet.Cell(row, 7).Value = order.StatusName;
                worksheet.Cell(row, 8).Value = order.TotalAmount;
                worksheet.Cell(row, 9).Value = order.CreatedAt;
                worksheet.Cell(row, 10).Value = order.InsertedAt;
                worksheet.Cell(row, 11).Value = order.UpdatedAt;

                // Format số cho Display ID và Total Amount
                if (order.DisplayId.HasValue)
                {
                    worksheet.Cell(row, 4).Style.NumberFormat.Format = "0";
                }
                if (order.TotalAmount.HasValue)
                {
                    worksheet.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
                }

                // Format ngày tháng
                worksheet.Cell(row, 9).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
                if (order.InsertedAt.HasValue)
                {
                    worksheet.Cell(row, 10).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
                }
                worksheet.Cell(row, 11).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";

                row++;
            }

            // Auto-fit columns
            worksheet.Columns().AdjustToContents();

            // Tạo tên file với timestamp
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var fileName = $"Orders_Export_{timestamp}.xlsx";
            var filePath = Path.Combine(AppContext.BaseDirectory, fileName);

            // Lưu file
            workbook.SaveAs(filePath);

            logger.LogInformation("");
            logger.LogInformation("✅ Đã xuất thành công {Count} orders ra file Excel!", orders.Count);
            logger.LogInformation("📁 File đã được lưu tại: {FilePath}", filePath);
            logger.LogInformation("");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi xuất file Excel");
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }
}

