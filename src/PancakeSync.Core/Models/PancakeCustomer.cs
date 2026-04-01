using System.Text.Json.Serialization;
using PancakeSync.Core.Models;

namespace PancakeSync.Core.Models;

/// <summary>
/// Model đại diện cho Customer từ Pancake API - Đầy đủ theo tài liệu API
/// </summary>
public class PancakeCustomer
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("customer_id")]
    public string? CustomerId { get; set; }

    [JsonPropertyName("shop_customer_id")]
    public string? ShopCustomerId { get; set; }

    // Thông tin cơ bản
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("fb_id")]
    public string? FbId { get; set; }

    [JsonPropertyName("gender")]
    public string? Gender { get; set; }

    [JsonPropertyName("date_of_birth")]
    [System.Text.Json.Serialization.JsonConverter(typeof(NullableDateTimeConverter))]
    public DateTime? DateOfBirth { get; set; }

    // Liên hệ
    [JsonPropertyName("phone_numbers")]
    public List<string>? PhoneNumbers { get; set; }

    [JsonPropertyName("emails")]
    public List<string>? Emails { get; set; }

    [JsonPropertyName("conversation_link")]
    public string? ConversationLink { get; set; }

    // Thông tin khác
    [JsonPropertyName("assigned_user_id")]
    public string? AssignedUserId { get; set; }

    [JsonPropertyName("level_id")]
    public string? LevelId { get; set; }

    [JsonPropertyName("referral_code")]
    public string? ReferralCode { get; set; }

    [JsonPropertyName("reward_point")]
    public decimal? RewardPoint { get; set; }

    [JsonPropertyName("is_block")]
    public bool? IsBlock { get; set; }

    [JsonPropertyName("is_discount_by_level")]
    public bool? IsDiscountByLevel { get; set; }

    // Thống kê
    [JsonPropertyName("order_count")]
    public int? OrderCount { get; set; }

    [JsonPropertyName("succeed_order_count")]
    public int? SucceedOrderCount { get; set; }

    [JsonPropertyName("purchased_amount")]
    public long? PurchasedAmount { get; set; }

    [JsonPropertyName("last_order_at")]
    public DateTime? LastOrderAt { get; set; }

    [JsonPropertyName("inserted_at")]
    [System.Text.Json.Serialization.JsonConverter(typeof(NullableDateTimeConverter))]
    public DateTime? InsertedAt { get; set; }

    // Nested objects
    [JsonPropertyName("notes")]
    public List<object>? Notes { get; set; }

    [JsonPropertyName("shop_customer_address")]
    public List<object>? ShopCustomerAddress { get; set; }

    [JsonPropertyName("tags")]
    public List<string>? Tags { get; set; }
}
