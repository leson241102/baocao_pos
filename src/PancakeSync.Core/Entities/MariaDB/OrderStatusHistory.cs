using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho OrderStatusHistory (Lịch sử trạng thái) - MariaDB Schema
/// </summary>
[Table("order_status_histories")]
public class OrderStatusHistory
{
    [Key]
    [Column("id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; } // BIGINT(20) UNSIGNED AUTO_INCREMENT - dùng long để tương thích

    [Required]
    [Column("order_id")]
    public long OrderId { get; set; } // BIGINT(20) UNSIGNED FK - dùng long để tương thích

    [Column("old_status")]
    public int? OldStatus { get; set; } // INT thay vì VARCHAR

    [Column("new_status")]
    public int NewStatus { get; set; } // INT thay vì VARCHAR

    [Column("editor_id")]
    [MaxLength(64)]
    public string? EditorId { get; set; } // Thay cho ChangedBy

    [Column("editor_name")]
    [MaxLength(255)]
    public string? EditorName { get; set; }

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } // Thay cho ChangedAt

    // Navigation properties
    [ForeignKey("OrderId")]
    public Order? Order { get; set; }
}
