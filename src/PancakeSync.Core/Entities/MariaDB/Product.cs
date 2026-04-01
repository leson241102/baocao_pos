using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho Product (Sản phẩm) - MariaDB Schema
/// </summary>
[Table("products")]
public class Product
{
    [Key]
    [Column("id")]
    [MaxLength(64)]
    public string Id { get; set; } = string.Empty; // VARCHAR(64) UUID từ POS

    [Column("shop_id")]
    public long ShopId { get; set; } // Dùng long để tương thích

    [Column("name")]
    [MaxLength(512)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Mã sản phẩm từ POS (custom_id trong bảng products)
    /// </summary>
    [Column("custom_id")]
    [MaxLength(64)]
    public string? CustomId { get; set; }

    [Column("display_id")]
    [MaxLength(64)]
    public string? DisplayId { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    [Column("is_composite")]
    public int? IsComposite { get; set; } // 0 = không phải composite, 1 = composite

    // Navigation properties
    public ICollection<ProductVariation>? Variations { get; set; }
}
