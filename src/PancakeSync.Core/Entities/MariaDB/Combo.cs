using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho Combo (Cấu hình LT) - MariaDB Schema
/// </summary>
[Table("combo")]
public class Combo
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Column("combo_name")]
    [MaxLength(255)]
    public string ComboName { get; set; } = string.Empty;

    [Column("product_id")]
    [MaxLength(64)]
    public string? ProductId { get; set; }

    [Column("variation_id")]
    [MaxLength(64)]
    public string? VariationId { get; set; }

    [Column("product_name")]
    [MaxLength(512)]
    public string ProductName { get; set; } = string.Empty;

    [Column("unit_price", TypeName = "DECIMAL(18,4)")]
    public decimal UnitPrice { get; set; }

    [Column("quantity")]
    public int Quantity { get; set; }

    [Column("amount", TypeName = "DECIMAL(18,4)")]
    public decimal Amount { get; set; }

    [Column("combo_price", TypeName = "DECIMAL(18,4)")]
    public decimal ComboPrice { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Column("combo_type")]
    [MaxLength(10)]
    public string? ComboType { get; set; } = "LT"; // 'LT' hoặc 'LT_1_2'

    // Navigation properties
    [ForeignKey("ProductId")]
    public Product? Product { get; set; }

    [ForeignKey("VariationId")]
    public ProductVariation? Variation { get; set; }
}

