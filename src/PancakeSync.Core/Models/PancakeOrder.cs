using System.Text.Json.Serialization;
using PancakeSync.Core.Converters;

namespace PancakeSync.Core.Models;

/// <summary>
/// Model đại diện cho Order từ Pancake API - Đầy đủ theo tài liệu API
/// </summary>
public class PancakeOrder
{
    // ID và mã đơn
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("display_id")]
    public int? DisplayId { get; set; }

    [JsonPropertyName("custom_id")]
    public string? CustomId { get; set; }

    [JsonPropertyName("system_id")]
    public int? SystemId { get; set; }

    [JsonPropertyName("order_sn")]
    public string? OrderSn { get; set; }

    [JsonPropertyName("order_currency")]
    public string? OrderCurrency { get; set; }

    // Trạng thái
    [JsonPropertyName("status")]
    public int? Status { get; set; }

    [JsonPropertyName("status_name")]
    public string? StatusName { get; set; }

    [JsonPropertyName("sub_status")]
    public int? SubStatus { get; set; }

    [JsonPropertyName("is_locked")]
    public bool? IsLocked { get; set; }

    [JsonPropertyName("is_free_shipping")]
    public bool? IsFreeShipping { get; set; }

    [JsonPropertyName("is_from_ecommerce")]
    public bool? IsFromEcommerce { get; set; }

    [JsonPropertyName("is_linked_partner")]
    public bool? IsLinkedPartner { get; set; }

    [JsonPropertyName("is_live_shopping")]
    public bool? IsLiveShopping { get; set; }

    [JsonPropertyName("is_livestream")]
    public bool? IsLivestream { get; set; }

    [JsonPropertyName("is_smc")]
    public bool? IsSmc { get; set; }

    [JsonPropertyName("received_at_shop")]
    public bool? ReceivedAtShop { get; set; }

    // Thông tin khách hàng
    [JsonPropertyName("customer_id")]
    public string? CustomerId { get; set; }

    [JsonPropertyName("shop_customer_id")]
    public string? ShopCustomerId { get; set; }

    [JsonPropertyName("shop_customer_address_id")]
    public string? ShopCustomerAddressId { get; set; }

    [JsonPropertyName("duplicated_customer")]
    public bool? DuplicatedCustomer { get; set; }

    [JsonPropertyName("duplicated_phone")]
    public bool? DuplicatedPhone { get; set; }

    // Thông tin người tạo/chỉnh sửa
    [JsonPropertyName("creator_id")]
    public string? CreatorId { get; set; }

    [JsonPropertyName("last_editor_id")]
    public string? LastEditorId { get; set; }

    [JsonPropertyName("assigning_care_id")]
    public string? AssigningCareId { get; set; }

    [JsonPropertyName("assigning_seller_id")]
    public string? AssigningSellerId { get; set; }

    [JsonPropertyName("lock_order_by_user")]
    public string? LockOrderByUser { get; set; }

    // Thông tin marketer
    [JsonPropertyName("marketer_id")]
    public string? MarketerId { get; set; }

    [JsonPropertyName("pke_mkter")]
    public string? PkeMkter { get; set; }

    [JsonPropertyName("post_id")]
    public string? PostId { get; set; }

    [JsonPropertyName("page_id")]
    public string? PageId { get; set; }

    [JsonPropertyName("order_sources")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? OrderSources { get; set; }

    [JsonPropertyName("order_sources_name")]
    public string? OrderSourcesName { get; set; }

    [JsonPropertyName("ads_source")]
    public string? AdsSource { get; set; }

    [JsonPropertyName("account")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Account { get; set; }

    [JsonPropertyName("account_name")]
    public string? AccountName { get; set; }

    // Thông tin vận chuyển
    [JsonPropertyName("partner_id")]
    public int? PartnerId { get; set; }

    [JsonPropertyName("partner_fee")]
    public long? PartnerFee { get; set; }

    [JsonPropertyName("shipping_fee")]
    public long? ShippingFee { get; set; }

    [JsonPropertyName("cost_surcharge")]
    public long? CostSurcharge { get; set; }

    [JsonPropertyName("surcharge")]
    public long? Surcharge { get; set; }

    [JsonPropertyName("customer_pay_fee")]
    public bool? CustomerPayFee { get; set; }

    [JsonPropertyName("tracking_link")]
    public string? TrackingLink { get; set; }

    // Thông tin thanh toán
    [JsonPropertyName("cash")]
    public long? Cash { get; set; }

    [JsonPropertyName("cod")]
    public long? Cod { get; set; }

    [JsonPropertyName("transfer_money")]
    public long? TransferMoney { get; set; }

    [JsonPropertyName("charged_by_card")]
    public long? ChargedByCard { get; set; }

    [JsonPropertyName("charged_by_fundiin")]
    public long? ChargedByFundiin { get; set; }

    [JsonPropertyName("charged_by_kredivo")]
    public long? ChargedByKredivo { get; set; }

    [JsonPropertyName("charged_by_momo")]
    public long? ChargedByMomo { get; set; }

    [JsonPropertyName("charged_by_qrpay")]
    public long? ChargedByQrpay { get; set; }

    [JsonPropertyName("charged_by_vnpay")]
    public long? ChargedByVnpay { get; set; }

    [JsonPropertyName("money_to_collect")]
    public long? MoneyToCollect { get; set; }

    // Giá trị đơn hàng
    [JsonPropertyName("total_price")]
    public long? TotalPrice { get; set; }

    [JsonPropertyName("total_discount")]
    public long? TotalDiscount { get; set; }

    [JsonPropertyName("discount")]
    public long? Discount { get; set; }

    [JsonPropertyName("discount_by_customer_level")]
    public long? DiscountByCustomerLevel { get; set; }

    [JsonPropertyName("tax")]
    public long? Tax { get; set; }

    [JsonPropertyName("fee_marketplace")]
    public long? FeeMarketplace { get; set; }

    [JsonPropertyName("total_quantity")]
    public int? TotalQuantity { get; set; }

    // Thông tin khác
    [JsonPropertyName("conversation_id")]
    public string? ConversationId { get; set; }

    [JsonPropertyName("warehouse_id")]
    public string? WarehouseId { get; set; }

    [JsonPropertyName("shop_id")]
    public int? ShopId { get; set; }

    [JsonPropertyName("shop_partner_id")]
    public int? ShopPartnerId { get; set; }

    [JsonPropertyName("marketplace_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? MarketplaceId { get; set; }

    [JsonPropertyName("printing_count")]
    public int? PrintingCount { get; set; }

    [JsonPropertyName("returned_reason")]
    public int? ReturnedReason { get; set; }

    // Thời gian
    [JsonPropertyName("inserted_at")]
    public DateTime? InsertedAt { get; set; }

    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }

    [JsonPropertyName("last_update_status_at")]
    public DateTime? LastUpdateStatusAt { get; set; }

    [JsonPropertyName("estimate_delivery_date")]
    public DateTime? EstimateDeliveryDate { get; set; }

    [JsonPropertyName("paid_at")]
    public DateTime? PaidAt { get; set; }

    [JsonPropertyName("picked_up_at")]
    public DateTime? PickedUpAt { get; set; }

    [JsonPropertyName("time_assign_care")]
    public DateTime? TimeAssignCare { get; set; }

    [JsonPropertyName("time_assign_marketer")]
    public DateTime? TimeAssignMarketer { get; set; }

    [JsonPropertyName("time_send_partner")]
    public DateTime? TimeSendPartner { get; set; }

    // Ghi chú
    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("note_print")]
    public string? NotePrint { get; set; }

    [JsonPropertyName("note_image")]
    public List<string>? NoteImage { get; set; }

    // Nested objects - lưu dưới dạng JSON
    [JsonPropertyName("items")]
    public List<PancakeOrderItem>? Items { get; set; }

    [JsonPropertyName("shipping_address")]
    public object? ShippingAddress { get; set; }

    [JsonPropertyName("partner")]
    public object? Partner { get; set; }

    [JsonPropertyName("customer")]
    public object? Customer { get; set; }

    [JsonPropertyName("creator")]
    public object? Creator { get; set; }

    [JsonPropertyName("last_editor")]
    public object? LastEditor { get; set; }

    [JsonPropertyName("marketer")]
    public object? Marketer { get; set; }

    [JsonPropertyName("assigning_care")]
    public object? AssigningCare { get; set; }

    [JsonPropertyName("assigning_seller")]
    public object? AssigningSeller { get; set; }

    [JsonPropertyName("warehouse_info")]
    public object? WarehouseInfo { get; set; }

    [JsonPropertyName("histories")]
    public List<object>? Histories { get; set; }

    [JsonPropertyName("status_history")]
    public List<object>? StatusHistory { get; set; }

    [JsonPropertyName("tags")]
    public List<object>? Tags { get; set; }

    [JsonPropertyName("activated_combo_products")]
    public object? ActivatedComboProducts { get; set; }

    [JsonPropertyName("activated_promotion_advances")]
    public List<object>? ActivatedPromotionAdvances { get; set; }

    [JsonPropertyName("additional_info")]
    public object? AdditionalInfo { get; set; }

    [JsonPropertyName("advanced_platform_fee")]
    public object? AdvancedPlatformFee { get; set; }

    [JsonPropertyName("bank_payments")]
    public object? BankPayments { get; set; }

    [JsonPropertyName("bank_transfer_images")]
    public List<string>? BankTransferImages { get; set; }

    [JsonPropertyName("call_laters")]
    public List<object>? CallLaters { get; set; }

    [JsonPropertyName("customer_referral_code")]
    public object? CustomerReferralCode { get; set; }

    [JsonPropertyName("free_products_priced_between_approx")]
    public object? FreeProductsPricedBetweenApprox { get; set; }

    [JsonPropertyName("invoice_info_list")]
    public List<object>? InvoiceInfoList { get; set; }

    [JsonPropertyName("payment_purchase_histories")]
    public List<object>? PaymentPurchaseHistories { get; set; }

    [JsonPropertyName("prepaid_by_point")]
    public object? PrepaidByPoint { get; set; }

    [JsonPropertyName("reports_by_phone")]
    public object? ReportsByPhone { get; set; }

    [JsonPropertyName("reward_points_for_old_customers")]
    public object? RewardPointsForOldCustomers { get; set; }

    [JsonPropertyName("viewing")]
    public List<object>? Viewing { get; set; }

    [JsonPropertyName("einvoices")]
    public List<object>? Einvoices { get; set; }

    [JsonPropertyName("order_returned_ids")]
    [JsonConverter(typeof(FlexibleStringOrArrayConverter))]
    public string? OrderReturnedIds { get; set; }

    // Shopify fields
    [JsonPropertyName("shopify_order_id")]
    public string? ShopifyOrderId { get; set; }

    [JsonPropertyName("shopify_draft_order_id")]
    public string? ShopifyDraftOrderId { get; set; }

    [JsonPropertyName("shopify_abandon_checkout_id")]
    public int? ShopifyAbandonCheckoutId { get; set; }
}

    public class PancakeOrderItem
    {
        [JsonPropertyName("id")]
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string Id { get; set; } = string.Empty;

    [JsonPropertyName("product_id")]
    public string? ProductId { get; set; }

    [JsonPropertyName("variation_id")]
    public string? VariationId { get; set; }

    [JsonPropertyName("quantity")]
    public int? Quantity { get; set; }

    [JsonPropertyName("returned_count")]
    public int? ReturnedCount { get; set; }

    [JsonPropertyName("discount_each_product")]
    public long? DiscountEachProduct { get; set; }

    [JsonPropertyName("is_bonus_product")]
    public bool? IsBonusProduct { get; set; }

    [JsonPropertyName("is_composite")]
    public bool? IsComposite { get; set; }

    [JsonPropertyName("is_discount_percent")]
    public bool? IsDiscountPercent { get; set; }

    [JsonPropertyName("is_wholesale")]
    public bool? IsWholesale { get; set; }

    [JsonPropertyName("one_time_product")]
    public bool? OneTimeProduct { get; set; }

    [JsonPropertyName("measure_group_id")]
    public int? MeasureGroupId { get; set; }

    [JsonPropertyName("note")]
    public string? Note { get; set; }

    [JsonPropertyName("note_product")]
    public string? NoteProduct { get; set; }

    [JsonPropertyName("assigning_seller_id")]
    public string? AssigningSellerId { get; set; }

    [JsonPropertyName("inserted_at")]
    public DateTime? InsertedAt { get; set; }

    [JsonPropertyName("components")]
    public List<object>? Components { get; set; }

    [JsonPropertyName("variation_info")]
    public object? VariationInfo { get; set; }

    [JsonPropertyName("quantity_by_combo_products")]
    public List<object>? QuantityByComboProducts { get; set; }
}
