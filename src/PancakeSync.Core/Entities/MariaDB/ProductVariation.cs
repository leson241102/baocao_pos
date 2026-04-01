using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho ProductVariation (Biến thể sản phẩm) - MariaDB Schema
/// </summary>
[Table("product_variations")]
public class ProductVariation
{
    [Key]
    [Column("id")]
    [MaxLength(64)]
    public string Id { get; set; } = string.Empty;

    [Required]
    [Column("product_id")]
    [MaxLength(64)]
    public string ProductId { get; set; } = string.Empty;

    [Column("shop_id")]
    public long ShopId { get; set; } // Dùng long để tương thích

    [Column("name")]
    [MaxLength(512)]
    public string Name { get; set; } = string.Empty;

    [Column("retail_price", TypeName = "decimal(18,4)")]
    public decimal RetailPrice { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    [Column("is_composite")]
    public int? IsComposite { get; set; } // 0 = không phải composite, 1 = composite

    // Chỉ hiển thị biến thể cho combo khi is_locked = 0
    [Column("is_locked")]
    public int? IsLocked { get; set; }

    // Navigation properties
    [ForeignKey("ProductId")]
    public Product? Product { get; set; }
}
