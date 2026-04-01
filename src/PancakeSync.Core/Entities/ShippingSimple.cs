using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Shipping (Vận chuyển) - Schema mới
/// </summary>
[Table("shipping")]
public class ShippingSimple
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column("order_id")]
    public Guid OrderId { get; set; }

    [Column("carrier")]
    [MaxLength(100)]
    public string? Carrier { get; set; }

    [Column("tracking_code")]
    [MaxLength(100)]
    public string? TrackingCode { get; set; }

    [Column("receiver_name")]
    [MaxLength(150)]
    public string? ReceiverName { get; set; }

    [Column("receiver_phone")]
    [MaxLength(20)]
    public string? ReceiverPhone { get; set; }

    [Column("receiver_address")]
    [MaxLength(255)]
    public string? ReceiverAddress { get; set; }

    [Column("shipping_status")]
    [MaxLength(50)]
    public string? ShippingStatus { get; set; }

    [Column("shipped_at")]
    public DateTime? ShippedAt { get; set; }

    [Column("delivered_at")]
    public DateTime? DeliveredAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    [ForeignKey("OrderId")]
    public OrderSimple? Order { get; set; }
}

