using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho OrderTag (N-N: Orders và Tags) - Schema mới
/// </summary>
[Table("order_tags")]
public class OrderTagSimple
{
    [Key]
    [Column("order_id")]
    public Guid OrderId { get; set; }

    [Key]
    [Column("tag_id")]
    public Guid TagId { get; set; }

    // Navigation properties
    [ForeignKey("OrderId")]
    public OrderSimple? Order { get; set; }

    [ForeignKey("TagId")]
    public TagSimple? Tag { get; set; }
}

