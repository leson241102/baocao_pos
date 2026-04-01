using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho ProductSubstitution (Nhóm thuốc thay thế) - MariaDB Schema
/// Cấu trúc mới: Một nhóm thuốc có thể thay thế cho nhau
/// </summary>
[Table("product_substitutions")]
public class ProductSubstitution
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    // Nhóm thuốc thay thế
    [Required]
    [Column("group_id")]
    public long GroupId { get; set; }

    [Required]
    [Column("group_name")]
    [MaxLength(255)]
    public string GroupName { get; set; } = string.Empty;

    // Thuốc trong nhóm
    [Required]
    [Column("product_id")]
    [MaxLength(64)]
    public string ProductId { get; set; } = string.Empty;

    [Column("variation_id")]
    [MaxLength(64)]
    public string? VariationId { get; set; }

    [Column("quantity")]
    public int Quantity { get; set; } = 1;

    // Thời gian
    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey("ProductId")]
    public Product? Product { get; set; }

    [ForeignKey("VariationId")]
    public ProductVariation? Variation { get; set; }
}
