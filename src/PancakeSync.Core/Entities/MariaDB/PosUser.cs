using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho PosUser (Nhân viên) - MariaDB Schema
/// </summary>
[Table("pos_users")]
public class PosUser
{
    [Key]
    [Column("id")]
    [MaxLength(64)]
    public string Id { get; set; } = string.Empty; // VARCHAR(64) UUID từ POS

    [Column("name")]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty; // Thay cho FullName

    [Column("email")]
    [MaxLength(255)]
    public string? Email { get; set; }

    [Column("fb_id")]
    [MaxLength(64)]
    public string? FbId { get; set; }

    [Column("phone_number")]
    [MaxLength(20)]
    public string? PhoneNumber { get; set; }

    [Column("avatar_url")]
    [MaxLength(1024)]
    public string? AvatarUrl { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }
}
