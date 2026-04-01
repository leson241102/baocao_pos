using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Page (Fanpage / Shop)
/// </summary>
[Table("pages")]
public class Page
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column("pancake_page_id")]
    [MaxLength(100)]
    public string PancakePageId { get; set; } = string.Empty;

    [Column("name")]
    [MaxLength(150)]
    public string? Name { get; set; }

    [Column("channel_id")]
    public int? ChannelId { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    [ForeignKey("ChannelId")]
    public Channel? Channel { get; set; }
}


