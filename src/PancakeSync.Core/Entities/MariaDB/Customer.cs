using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho Customer (Khách hàng) - MariaDB Schema
/// </summary>
[Table("customers")]
public class Customer
{
    [Key]
    [Column("id")]
    [MaxLength(64)]
    public string Id { get; set; } = string.Empty; // VARCHAR(64) UUID từ POS

    [Column("shop_id")]
    public long ShopId { get; set; } // Dùng long để tương thích

    [Column("name")]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty; // Thay cho FullName

    [Column("fb_id")]
    [MaxLength(128)]
    public string? FbId { get; set; } // Thay cho FacebookId

    [Column("gender")]
    [MaxLength(16)]
    public string? Gender { get; set; }

    [Column("inserted_at")]
    public DateTime InsertedAt { get; set; }

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    [Column("lt_real", TypeName = "decimal(10,2)")]
    public decimal? LtReal { get; set; } // Số lần mua thực tế thuộc combo (LT thực tế) - có thể là 0.5 cho combo 1/2

    /// <summary>LT do người dùng nhập (đối soát trên màn Check LT Real).</summary>
    [Column("lt_tay", TypeName = "decimal(10,2)")]
    public decimal? LtTay { get; set; }

    /// <summary>Ghi chú đối soát LT (người dùng nhập).</summary>
    [Column("note")]
    public string? Note { get; set; }

    // Navigation properties
    public ICollection<CustomerPhoneNumber>? PhoneNumbers { get; set; }
}
