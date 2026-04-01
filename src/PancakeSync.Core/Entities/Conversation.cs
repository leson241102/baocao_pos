using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Conversation (Luồng chat) - Schema mới
/// </summary>
[Table("conversations")]
public class Conversation
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("pancake_conversation_id")]
    [MaxLength(100)]
    public string? PancakeConversationId { get; set; }

    [Column("customer_id")]
    public Guid? CustomerId { get; set; }

    [Column("page_id")]
    public Guid? PageId { get; set; }

    [Column("channel_id")]
    public int? ChannelId { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey("CustomerId")]
    public CustomerSimple? Customer { get; set; }

    [ForeignKey("PageId")]
    public Page? Page { get; set; }

    [ForeignKey("ChannelId")]
    public Channel? Channel { get; set; }

    public ICollection<Message>? Messages { get; set; }
}

