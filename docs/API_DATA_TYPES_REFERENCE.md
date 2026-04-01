# API Data Types Reference - Pancake POS Orders API

Tài liệu này mô tả các kiểu dữ liệu từ Pancake POS API và cách chúng được map vào database.

## Order Item Fields

| API Field | API Type | Model Type | Entity Type | SQL Type | Nullable | Notes |
|-----------|----------|------------|-------------|----------|----------|-------|
| `id` | integer | `string` (FlexibleStringConverter) | `string? PancakeItemId` | `TEXT` | Yes | Có thể là string hoặc number |
| `product_id` | string | `string?` | `string? ProductId` | `TEXT` | Yes | UUID format |
| `variation_id` | string | `string?` | `string? VariationId` | `TEXT` | Yes | UUID format |
| `quantity` | integer | `int?` | `int? Quantity` | `INTEGER` | Yes | |
| `returned_count` | integer | `int?` | `int? ReturnedCount` | `INTEGER` | Yes | Có thể null |
| `discount_each_product` | integer | `long?` | `long? DiscountEachProduct` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `is_bonus_product` | boolean | `bool?` | `bool IsBonusProduct` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `is_composite` | boolean | `bool?` | `bool IsComposite` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `is_discount_percent` | boolean | `bool?` | `bool IsDiscountPercent` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `is_wholesale` | boolean | `bool?` | `bool IsWholesale` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `one_time_product` | boolean | `bool?` | `bool OneTimeProduct` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `measure_group_id` | integer | `int?` | `long? MeasureGroupId` | `BIGINT` | Yes | Cast từ int? sang long? |
| `note` | string | `string?` | `string? Note` | `TEXT` | Yes | |
| `note_product` | string | `string?` | `string? NoteProduct` | `TEXT` | Yes | |
| `inserted_at` | date-time | `DateTime?` | `DateTime? InsertedAt` | `TIMESTAMP` | Yes | ISO 8601 format |

## Order Fields

| API Field | API Type | Model Type | Entity Type | SQL Type | Nullable | Notes |
|-----------|----------|------------|-------------|----------|----------|-------|
| `id` | integer | `string` (FlexibleStringConverter) | `string PancakeId` | `TEXT UNIQUE` | No | Có thể là string hoặc number |
| `system_id` | integer | `int?` | `int? SystemId` | `INTEGER` | Yes | |
| `shop_id` | integer | `int?` | `int? ShopId` | `INTEGER` | Yes | |
| `status` | integer | `int?` | `int? Status` | `INTEGER` | Yes | |
| `printing_count` | integer | `int?` | `int PrintingCount` | `INTEGER DEFAULT 0` | No | Có DEFAULT 0, nhưng API có thể trả về null |
| `custom_id` | string | `string?` | `string? CustomId` | `TEXT` | Yes | Có thể null |
| `note_print` | string | `string?` | `string? NotePrint` | `TEXT` | Yes | Có thể null |
| `order_returned_ids` | string | `string?` | `string? OrderReturnedIds` | `TEXT` | Yes | Có thể null |
| `lock_order_by_user` | string | `string?` | `string? LockOrderByUser` | `TEXT` | Yes | Có thể null |
| `ads_source` | string | `string?` | `string? AdsSource` | `TEXT` | Yes | Có thể null |
| `shopify_order_id` | string | `string?` | `string? ShopifyOrderId` | `TEXT` | Yes | Có thể null (chưa có trong schema) |
| `shopify_draft_order_id` | string | `string?` | `string? ShopifyDraftOrderId` | `TEXT` | Yes | Có thể null (chưa có trong schema) |
| `shopify_abandon_checkout_id` | integer | `int?` | `int? ShopifyAbandonCheckoutId` | `INTEGER` | Yes | Có thể null (chưa có trong schema) |
| `cash` | integer | `long?` | `long? Cash` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `cod` | integer | `long?` | `long? Cod` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `total_price` | integer | `long?` | `long? TotalPrice` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `total_discount` | integer | `long?` | `long? TotalDiscount` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `shipping_fee` | integer | `long?` | `long? ShippingFee` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `partner_fee` | integer | `long?` | `long? PartnerFee` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `fee_marketplace` | integer | `long?` | `long? FeeMarketplace` | `BIGINT` | Yes | Tiền tệ (số nguyên) |
| `customer_pay_fee` | boolean | `bool?` | `bool CustomerPayFee` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `is_free_shipping` | boolean | `bool?` | `bool IsFreeShipping` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `is_locked` | boolean | `bool?` | `bool IsLocked` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `received_at_shop` | boolean | `bool?` | `bool ReceivedAtShop` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `duplicated_customer` | boolean | `bool?` | `bool DuplicatedCustomer` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `duplicated_phone` | boolean | `bool?` | `bool DuplicatedPhone` | `BOOLEAN DEFAULT FALSE` | No | Có DEFAULT FALSE |
| `inserted_at` | date-time | `DateTime?` | `DateTime? InsertedAt` | `TIMESTAMP` | Yes | ISO 8601 format |
| `updated_at` | date-time | `DateTime?` | `DateTime? UpdatedAt` | `TIMESTAMP` | Yes | ISO 8601 format |
| `last_update_status_at` | date-time | `DateTime?` | `DateTime? LastUpdateStatusAt` | `TIMESTAMP` | Yes | ISO 8601 format |
| `estimate_delivery_date` | date-time | `DateTime?` | `DateTime? EstimateDeliveryDate` | `TIMESTAMP` | Yes | ISO 8601 format |
| `time_assign_care` | date-time | `DateTime?` | `DateTime? TimeAssignCare` | `TIMESTAMP` | Yes | ISO 8601 format |
| `time_assign_marketer` | date-time | `DateTime?` | `DateTime? TimeAssignMarketer` | `TIMESTAMP` | Yes | ISO 8601 format |
| `time_send_partner` | date-time | `DateTime?` | `DateTime? TimeSendPartner` | `TIMESTAMP` | Yes | ISO 8601 format |

## Các trường đã được cập nhật

1. **printing_count**: API có thể trả về null, nhưng Entity là non-nullable với DEFAULT 0 và mapping sử dụng `?? 0` - đúng.
2. **Shopify fields**: `shopify_order_id`, `shopify_draft_order_id`, `shopify_abandon_checkout_id` - đã được thêm vào Model, Entity và SQL schema.
3. **time_assign_seller**: Đã có trong schema và Entity.

## Tóm tắt kiểu dữ liệu

- **Integer fields**: `INTEGER` trong SQL, `int?` trong C# (nullable)
- **Monetary fields**: `BIGINT` trong SQL, `long?` trong C# (số nguyên, không có decimal)
- **Boolean fields**: `BOOLEAN DEFAULT FALSE` trong SQL, `bool` trong C# (non-nullable với `?? false` mapping)
- **String fields**: `TEXT` trong SQL, `string?` trong C# (nullable)
- **DateTime fields**: `TIMESTAMP` trong SQL, `DateTime?` trong C# (ISO 8601 format)
- **ID fields**: `TEXT` trong SQL, `string` hoặc `string?` trong C# (có thể là string hoặc number từ API)

## Mapping Logic

- **Boolean fields**: Nếu API trả về null, map thành `false` (sử dụng `?? false`)
- **Integer fields**: Nếu API trả về null, giữ nguyên null (nullable)
- **Monetary fields**: Tất cả là `BIGINT` trong SQL, `long?` trong C# (số nguyên, không có decimal)
- **DateTime fields**: Tất cả là `TIMESTAMP` trong SQL, `DateTime?` trong C# (ISO 8601 format)
- **String fields**: Tất cả là `TEXT` trong SQL, `string?` trong C# (có thể null)

