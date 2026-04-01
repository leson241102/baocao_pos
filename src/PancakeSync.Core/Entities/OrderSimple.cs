using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PancakeSync.Core.Entities;

/// <summary>
/// Entity đại diện cho Order (Đơn hàng) - Schema mới
/// </summary>
[Table("orders")]
public class OrderSimple
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column("pancake_order_id")]
    [MaxLength(100)]
    public string PancakeOrderId { get; set; } = string.Empty;

    /// <summary>Mã đơn (order_code) — đồng bộ từ OrderSn / POS.</summary>
    [Column("order_code")]
    [MaxLength(100)]
    public string? OrderCode { get; set; }

    // Foreign Keys
    [Column("customer_id")]
    public Guid? CustomerId { get; set; }

    [Column("user_id")]
    public Guid? UserId { get; set; }

    [Column("page_id")]
    public Guid? PageId { get; set; }

    [Column("channel_id")]
    public int? ChannelId { get; set; }

    // Thông tin đơn hàng — mã hiển thị/đối chiếu POS: order_code

    [Column("status")]
    [MaxLength(50)]
    public string? Status { get; set; }

    [Column("total_amount", TypeName = "decimal(18,2)")]
    public decimal? TotalAmount { get; set; }

    [Column("shipping_fee", TypeName = "decimal(18,2)")]
    public decimal? ShippingFee { get; set; }

    [Column("discount", TypeName = "decimal(18,2)")]
    public decimal? Discount { get; set; }

    [Column("cod_amount", TypeName = "decimal(18,2)")]
    public decimal? CodAmount { get; set; }

    [Column("money_to_collect", TypeName = "decimal(18,2)")]
    public decimal? MoneyToCollect { get; set; }

    // Thông tin bổ sung
    [Column("display_id")]
    public int? DisplayId { get; set; }

    [Column("custom_id")]
    [MaxLength(100)]
    public string? CustomId { get; set; }

    [Column("system_id")]
    public int? SystemId { get; set; }

    [Column("order_currency")]
    [MaxLength(10)]
    public string? OrderCurrency { get; set; }

    [Column("sub_status")]
    [MaxLength(50)]
    public string? SubStatus { get; set; }

    [Column("status_name")]
    [MaxLength(100)]
    public string? StatusName { get; set; }

    [Column("total_quantity")]
    public int? TotalQuantity { get; set; }

    [Column("tax", TypeName = "decimal(18,2)")]
    public decimal? Tax { get; set; }

    [Column("fee_marketplace", TypeName = "decimal(18,2)")]
    public decimal? FeeMarketplace { get; set; }

    [Column("conversation_id")]
    [MaxLength(100)]
    public string? ConversationId { get; set; }

    [Column("warehouse_id")]
    [MaxLength(100)]
    public string? WarehouseId { get; set; }

    [Column("shop_id")]
    public int? ShopId { get; set; }

    [Column("order_sources")]
    [MaxLength(100)]
    public string? OrderSources { get; set; }

    [Column("order_sources_name")]
    [MaxLength(100)]
    public string? OrderSourcesName { get; set; }

    [Column("account_name")]
    [MaxLength(255)]
    public string? AccountName { get; set; }

    // Timestamps bổ sung
    [Column("paid_at")]
    public DateTime? PaidAt { get; set; }

    [Column("picked_up_at")]
    public DateTime? PickedUpAt { get; set; }

    [Column("time_assign_care")]
    public DateTime? TimeAssignCare { get; set; }

    [Column("time_assign_seller")]
    public DateTime? TimeAssignSeller { get; set; }

    [Column("last_update_status_at")]
    public DateTime? LastUpdateStatusAt { get; set; }

    [Column("inserted_at")]
    public DateTime? InsertedAt { get; set; }

    // Timestamps
    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey("CustomerId")]
    public CustomerSimple? Customer { get; set; }

    [ForeignKey("UserId")]
    public User? User { get; set; }

    [ForeignKey("PageId")]
    public Page? Page { get; set; }

    [ForeignKey("ChannelId")]
    public Channel? Channel { get; set; }

    public ICollection<OrderItemSimple>? OrderItems { get; set; }
    public ICollection<Payment>? Payments { get; set; }
    public ShippingSimple? Shipping { get; set; }
    public ICollection<OrderStatusHistorySimple>? OrderStatusHistories { get; set; }
    public ICollection<OrderTagSimple>? OrderTags { get; set; }
}

