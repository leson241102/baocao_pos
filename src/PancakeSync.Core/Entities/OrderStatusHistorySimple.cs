using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho OrderStatusHistory (Lịch sử trạng thái) - Schema mới
/// </summary>
[Table("order_status_history")]
public class OrderStatusHistorySimple
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column("order_id")]
    public Guid OrderId { get; set; }

    [Column("old_status")]
    [MaxLength(50)]
    public string? OldStatus { get; set; }

    [Column("new_status")]
    [MaxLength(50)]
    public string? NewStatus { get; set; }

    [Column("changed_by")]
    public Guid? ChangedBy { get; set; }

    [Column("note")]
    [MaxLength(255)]
    public string? Note { get; set; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey("OrderId")]
    public OrderSimple? Order { get; set; }

    [ForeignKey("ChangedBy")]
    public User? ChangedByUser { get; set; }
}

