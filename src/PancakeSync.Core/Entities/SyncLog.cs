using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity để log quá trình sync
/// </summary>
[Table("sync_logs")]
public class SyncLog
{
    [Key]
    [Column("id")]
    public long Id { get; set; }

    [Required]
    [Column("sync_name")]
    [MaxLength(100)]
    public string SyncName { get; set; } = string.Empty;

    [Column("last_sync_time")]
    public DateTime? LastSyncTime { get; set; }

    [Column("status")]
    [MaxLength(50)]
    public string Status { get; set; } = string.Empty; // Success, Failed, InProgress

    [Column("records_synced")]
    public int RecordsSynced { get; set; }

    [Column("error_message")]
    public string? ErrorMessage { get; set; }

    [Column("started_at")]
    public DateTime StartedAt { get; set; }

    [Column("completed_at")]
    public DateTime? CompletedAt { get; set; }

    [Column("duration_seconds")]
    public int? DurationSeconds { get; set; }
}

