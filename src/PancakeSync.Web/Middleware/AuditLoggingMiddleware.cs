using System.Diagnostics;
using System.Text;
using System.Text.Json;
using PancakeSync.Core.Entities.MariaDB;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Web.Middleware;

/// <summary>
/// Middleware để tự động log các request vào bảng audit_logs
/// </summary>
public class AuditLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuditLoggingMiddleware> _logger;

    // Danh sách các endpoint quan trọng cần log
    private static readonly HashSet<string> ImportantEndpoints = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/reports/performance", // Xem báo cáo
        "/api/reports/save-combos", // Lưu combo
        "/api/reports/combos", // Load combo / Xóa combo
        "/api/reports/products", // Load products
        "/api/reports/export", // Export Excel
        "/api/reports/check-ip", // Check IP
    };

    public AuditLoggingMiddleware(RequestDelegate next, ILogger<AuditLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider)
    {
        var stopwatch = Stopwatch.StartNew();
        var path = context.Request.Path.Value ?? string.Empty;
        var method = context.Request.Method;

        // Chỉ log các endpoint quan trọng hoặc POST/PUT/DELETE
        var shouldLog = ImportantEndpoints.Any(e => path.Contains(e, StringComparison.OrdinalIgnoreCase)) 
                     || method is "POST" or "PUT" or "DELETE";

        if (!shouldLog)
        {
            await _next(context);
            return;
        }

        _logger.LogDebug("🔍 AuditLoggingMiddleware: Logging request - Path={Path}, Method={Method}", path, method);

        var clientIp = GetClientIpAddress(context);
        var auditLog = new AuditLog
        {
            Action = GetActionFromPath(path, method), // Hành động: XEM_BAO_CAO, LUU_COMBO, etc.
            Resource = "API",
            RequestPath = path, // Đường dẫn API
            RequestMethod = method, // GET, POST, PUT, DELETE
            IpAddress = clientIp, // Địa chỉ IP (ví dụ: 192.168.1.0)
            UserAgent = context.Request.Headers["User-Agent"].ToString(), // Browser/Device info
            Status = "SUCCESS", // Trạng thái mặc định
            CreatedAt = DateTime.UtcNow
        };
        
        _logger.LogInformation("🔍 Audit Log: IP={Ip}, Action={Action}, Path={Path}, Method={Method}",
            clientIp, auditLog.Action, path, method);

        try
        {
            // Lấy thông tin user nếu có (có thể từ session, token, header, etc.)
            // Hiện tại chưa có authentication, nên để null
            // auditLog.UserId = context.User?.Identity?.Name;
            // auditLog.UserName = context.User?.FindFirst("name")?.Value;

            await _next(context);

            auditLog.StatusCode = context.Response.StatusCode;
            auditLog.Status = context.Response.StatusCode >= 400 ? "FAILED" : "SUCCESS";

            stopwatch.Stop();
            auditLog.Details = JsonSerializer.Serialize(new
            {
                durationMs = stopwatch.ElapsedMilliseconds,
                device = auditLog.UserAgent
            });
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            auditLog.Status = "ERROR";
            auditLog.StatusCode = 500;
            auditLog.ErrorMessage = ex.Message;
            auditLog.Details = JsonSerializer.Serialize(new
            {
                durationMs = stopwatch.ElapsedMilliseconds,
                device = auditLog.UserAgent
            });
            
            _logger.LogError(ex, "Error in AuditLoggingMiddleware: {Message}", ex.Message);
            throw;
        }
        finally
        {
            // Lưu log vào database (không làm fail request chính)
            try
            {
                using var scope = serviceProvider.CreateScope();
                var scopedDbContext = scope.ServiceProvider.GetRequiredService<MariaDBSyncDbContext>();
                scopedDbContext.AuditLogs.Add(auditLog);
                await scopedDbContext.SaveChangesAsync();
                _logger.LogInformation("✅ Đã lưu audit log: Action={Action}, IP={Ip}, Status={Status}",
                    auditLog.Action, auditLog.IpAddress, auditLog.Status);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ Không thể lưu audit log (không ảnh hưởng request): {Message}", ex.Message);
            }
        }
    }

    private static string GetActionFromPath(string path, string method)
    {
        if (path.Contains("/performance", StringComparison.OrdinalIgnoreCase))
            return "XEM_BAO_CAO"; // Xem báo cáo hiệu suất
        if (path.Contains("/save-combos", StringComparison.OrdinalIgnoreCase))
            return "LUU_COMBO"; // Lưu/chỉnh sửa combo
        if (path.Contains("/combos", StringComparison.OrdinalIgnoreCase) && method == "DELETE")
            return "XOA_COMBO"; // Xóa combo
        if (path.Contains("/combos", StringComparison.OrdinalIgnoreCase) && method == "GET")
            return "XEM_COMBO"; // Xem danh sách combo
        if (path.Contains("/products", StringComparison.OrdinalIgnoreCase))
            return "XEM_SAN_PHAM"; // Xem danh sách sản phẩm
        if (path.Contains("/export", StringComparison.OrdinalIgnoreCase))
            return "XUAT_EXCEL"; // Xuất Excel
        if (path.Contains("/check-ip", StringComparison.OrdinalIgnoreCase))
            return "KIEM_TRA_IP"; // Kiểm tra IP
        
        return $"{method}_{path.Split('/').LastOrDefault()?.ToUpper() ?? "UNKNOWN"}";
    }

    private static string? GetClientIpAddress(HttpContext context)
    {
        // Lấy IP từ header X-Forwarded-For (khi có proxy)
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            return forwardedFor.Split(',')[0].Trim();
        }

        // Lấy IP trực tiếp
        return context.Connection.RemoteIpAddress?.ToString();
    }
}

