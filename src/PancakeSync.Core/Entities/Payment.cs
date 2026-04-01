using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Payment (Thanh toán) - Schema mới
/// </summary>
[Table("payments")]
public class Payment
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column("order_id")]
    public Guid OrderId { get; set; }

    [Column("method")]
    [MaxLength(50)]
    public string? Method { get; set; }

    [Column("amount", TypeName = "decimal(18,2)")]
    public decimal? Amount { get; set; }

    [Column("paid_at")]
    public DateTime? PaidAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    [ForeignKey("OrderId")]
    public OrderSimple? Order { get; set; }
}

