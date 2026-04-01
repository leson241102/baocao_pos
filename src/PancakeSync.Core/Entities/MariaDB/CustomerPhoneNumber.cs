using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho CustomerPhoneNumber (Số điện thoại khách hàng) - MariaDB Schema
/// </summary>
[Table("customer_phone_numbers")]
public class CustomerPhoneNumber
{
    [Key]
    [Column("id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public long Id { get; set; } // Dùng long để tương thích

    [Required]
    [Column("customer_id")]
    [MaxLength(64)]
    public string CustomerId { get; set; } = string.Empty;

    [Required]
    [Column("phone_number")]
    [MaxLength(20)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Column("is_primary")]
    public bool IsPrimary { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    [ForeignKey("CustomerId")]
    public Customer? Customer { get; set; }
}
