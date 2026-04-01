using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Product (Sản phẩm) - Schema mới
/// </summary>
[Table("products")]
public class ProductSimple
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("pancake_product_id")]
    [MaxLength(100)]
    public string? PancakeProductId { get; set; }

    [Column("sku")]
    [MaxLength(50)]
    public string? Sku { get; set; }

    [Column("name")]
    [MaxLength(255)]
    public string? Name { get; set; }

    [Column("price", TypeName = "decimal(18,2)")]
    public decimal? Price { get; set; }

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

