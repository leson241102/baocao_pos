using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho OrderItem (Chi tiết đơn hàng) - MariaDB Schema
/// </summary>
[Table("order_items")]
public class OrderItem
{
    [Key]
    [Column("id")]
    public long Id { get; set; } // BIGINT(20) UNSIGNED từ POS item id - dùng long để tương thích

    [Required]
    [Column("order_id")]
    public long OrderId { get; set; } // BIGINT(20) UNSIGNED FK - dùng long để tương thích

    [Column("product_id")]
    [MaxLength(64)]
    public string? ProductId { get; set; } // VARCHAR(64) FK

    [Column("variation_id")]
    [MaxLength(64)]
    public string? VariationId { get; set; }

    [Column("variation_name")]
    [MaxLength(512)]
    public string? VariationName { get; set; } = string.Empty;

    [Column("quantity")]
    public int Quantity { get; set; }

    [Column("retail_price", TypeName = "decimal(18,4)")]
    public decimal RetailPrice { get; set; } // Thay cho Price

    [Column("total_discount", TypeName = "decimal(18,4)")]
    public decimal TotalDiscount { get; set; }

    // Navigation properties
    [ForeignKey("OrderId")]
    public Order? Order { get; set; }

    [ForeignKey("ProductId")]
    public Product? Product { get; set; }

    [ForeignKey("VariationId")]
    public ProductVariation? Variation { get; set; }
}
