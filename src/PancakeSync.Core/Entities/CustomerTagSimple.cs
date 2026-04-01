using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho CustomerTag (N-N: Customers và Tags) - Schema mới
/// </summary>
[Table("customer_tags")]
public class CustomerTagSimple
{
    [Key]
    [Column("customer_id")]
    public Guid CustomerId { get; set; }

    [Key]
    [Column("tag_id")]
    public Guid TagId { get; set; }

    // Navigation properties
    [ForeignKey("CustomerId")]
    public CustomerSimple? Customer { get; set; }

    [ForeignKey("TagId")]
    public TagSimple? Tag { get; set; }
}

