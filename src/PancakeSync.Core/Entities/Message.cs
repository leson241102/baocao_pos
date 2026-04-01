using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Message (Tin nhắn) - Schema mới
/// </summary>
[Table("messages")]
public class Message
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column("conversation_id")]
    public Guid ConversationId { get; set; }

    [Column("sender_type")]
    [MaxLength(20)]
    public string? SenderType { get; set; }

    [Column("sender_id")]
    public Guid? SenderId { get; set; }

    [Column("message_type")]
    [MaxLength(20)]
    public string? MessageType { get; set; }

    [Column("content")]
    public string? Content { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    [ForeignKey("ConversationId")]
    public Conversation? Conversation { get; set; }
}

