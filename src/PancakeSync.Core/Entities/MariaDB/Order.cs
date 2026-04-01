using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities.MariaDB;

/// <summary>
/// Entity đại diện cho Order (Đơn hàng) - MariaDB Schema
/// </summary>
[Table("orders")]
public class Order
{
    [Key]
    [Column("id")]
    public long Id { get; set; } // BIGINT(20) UNSIGNED — PK (thường trùng mã đơn POS / system_id)

    /// <summary>Mã đơn hiển thị / đối chiếu POS (cột order_code).</summary>
    [Column("order_code")]
    [MaxLength(64)]
    public string? OrderCode { get; set; }

    [Column("shop_id")]
    public long ShopId { get; set; }

    [Column("customer_id")]
    [MaxLength(64)]
    public string? CustomerId { get; set; }

    [Column("creator_id")]
    [MaxLength(64)]
    public string? CreatorId { get; set; } // Thay cho UserId

    [Column("assigning_care_id")]
    [MaxLength(64)]
    public string? AssigningCareId { get; set; }

    [Column("assigning_seller_id")]
    [MaxLength(64)]
    public string? AssigningSellerId { get; set; }

    [Column("status")]
    public int Status { get; set; } // INT thay vì VARCHAR

    [Column("status_name")]
    [MaxLength(64)]
    public string? StatusName { get; set; }

    [Column("sub_status")]
    [MaxLength(64)]
    public string? SubStatus { get; set; }

    [Column("total_price", TypeName = "decimal(18,4)")]
    public decimal TotalPrice { get; set; } // Thay cho TotalAmount, precision 18,4

    [Column("total_price_after_sub_discount", TypeName = "decimal(18,4)")]
    public decimal? TotalPriceAfterSubDiscount { get; set; }

    [Column("shipping_fee", TypeName = "decimal(18,4)")]
    public decimal ShippingFee { get; set; }

    /// <summary>Tổng tiền trả trước (cột prepaid).</summary>
    [Column("prepaid", TypeName = "decimal(18,4)")]
    public decimal? Prepaid { get; set; }

    [Column("cod", TypeName = "decimal(18,4)")]
    public decimal Cod { get; set; } // Thay cho CodAmount

    [Column("money_to_collect", TypeName = "decimal(18,4)")]
    public decimal MoneyToCollect { get; set; }

    [Column("total_discount", TypeName = "decimal(18,4)")]
    public decimal TotalDiscount { get; set; }

    [Column("tax", TypeName = "decimal(18,4)")]
    public decimal Tax { get; set; }

    [Column("order_sources")]
    public int? OrderSources { get; set; }

    [Column("order_sources_name")]
    [MaxLength(64)]
    public string? OrderSourcesName { get; set; }

    [Column("conversation_id")]
    [MaxLength(255)]
    public string? ConversationId { get; set; }

    [Column("warehouse_id")]
    [MaxLength(64)]
    public string? WarehouseId { get; set; }

    [Column("inserted_at")]
    public DateTime InsertedAt { get; set; } // Thay cho CreatedAt

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; }

    [Column("time_assign_care")]
    public DateTime? TimeAssignCare { get; set; }

    [Column("time_assign_seller")]
    public DateTime? TimeAssignSeller { get; set; }

    [Column("lt_type")]
    [MaxLength(10)]
    public string? LtType { get; set; } // FULL, HALF, ODD

    [Column("shipping_full_name")]
    [MaxLength(255)]
    public string? ShippingFullName { get; set; }

    [Column("shipping_phone_number")]
    [MaxLength(20)]
    public string? ShippingPhoneNumber { get; set; }

    /// <summary>TINYINT(0/1) trong DB; có thể NULL — coi NULL như false khi tính LT.</summary>
    [Column("tick")]
    public bool? Tick { get; set; }

    // Navigation properties
    [ForeignKey("CustomerId")]
    public Customer? Customer { get; set; }

    [ForeignKey("CreatorId")]
    public PosUser? Creator { get; set; } // Thay cho User

    public ICollection<OrderItem>? OrderItems { get; set; }
    public ICollection<OrderStatusHistory>? OrderStatusHistories { get; set; }
}
