using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho Audit Log - MariaDB Schema
/// Khớp với schema database thực tế
/// </summary>
[Table("audit_logs")]
public class AuditLog
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("user_id")]
    [MaxLength(64)]
    public string? UserId { get; set; } // ID người dùng (nếu có)

    [Column("user_name")]
    [MaxLength(255)]
    public string? UserName { get; set; } // Tên người dùng (nếu có)

    [Column("action")]
    [MaxLength(100)]
    public string Action { get; set; } = string.Empty; // VIEW_REPORT, SAVE_COMBO, ...

    [Column("resource")]
    [MaxLength(255)]
    public string? Resource { get; set; } // API endpoint, page name, ...

    [Column("ip_address")]
    [MaxLength(45)]
    public string? IpAddress { get; set; } // Địa chỉ IP

    [Column("user_agent")]
    [MaxLength(512)]
    public string? UserAgent { get; set; } // User Agent

    [Column("request_method")]
    [MaxLength(10)]
    public string? RequestMethod { get; set; } // GET, POST, PUT, DELETE

    [Column("request_path")]
    [MaxLength(512)]
    public string? RequestPath { get; set; } // Path

    [Column("status_code")]
    public int? StatusCode { get; set; } // HTTP Status Code

    [Column("status")]
    [MaxLength(50)]
    public string Status { get; set; } = "SUCCESS"; // SUCCESS, FAILED, ERROR

    [Column("error_message")]
    public string? ErrorMessage { get; set; } // Error message (nếu có)

    [Column("details")]
    public string? Details { get; set; } // JSON/text details (device, duration, params masked...)

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow; // Timestamp
}
