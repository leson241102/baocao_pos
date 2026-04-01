using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Customer (Khách hàng) - Schema mới
/// </summary>
[Table("customers")]
public class CustomerSimple
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("pancake_cus_id")]
    [MaxLength(100)]
    public string? PancakeCusId { get; set; }

    [Column("full_name")]
    [MaxLength(150)]
    public string? FullName { get; set; }

    [Column("phone")]
    [MaxLength(20)]
    public string? Phone { get; set; }

    [Column("email")]
    [MaxLength(150)]
    public string? Email { get; set; }

    [Column("facebook_id")]
    [MaxLength(100)]
    public string? FacebookId { get; set; }

    [Column("address")]
    [MaxLength(255)]
    public string? Address { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CustomerTagSimple>? CustomerTags { get; set; }
}

