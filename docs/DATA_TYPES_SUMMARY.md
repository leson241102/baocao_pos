# Tóm tắt Kiểu Dữ Liệu - Pancake POS Sync

## ✅ Đã được format đúng theo API

### 1. Order Item Fields

| Field | API Type | Database Type | Entity Type | Status |
|-------|----------|---------------|-------------|--------|
| `id` | integer | `TEXT` | `string? PancakeItemId` | ✅ Đúng |
| `returned_count` | integer | `INTEGER` | `int? ReturnedCount` | ✅ Đúng (nullable) |
| `measure_group_id` | integer | `BIGINT` | `long? MeasureGroupId` | ✅ Đúng (cast int? → long?) |
| `quantity` | integer | `INTEGER` | `int? Quantity` | ✅ Đúng |
| `discount_each_product` | integer | `BIGINT` | `long? DiscountEachProduct` | ✅ Đúng |
| `is_bonus_product` | boolean | `BOOLEAN DEFAULT FALSE` | `bool IsBonusProduct` | ✅ Đúng |
| `is_composite` | boolean | `BOOLEAN DEFAULT FALSE` | `bool IsComposite` | ✅ Đúng |
| `is_discount_percent` | boolean | `BOOLEAN DEFAULT FALSE` | `bool IsDiscountPercent` | ✅ Đúng |
| `is_wholesale` | boolean | `BOOLEAN DEFAULT FALSE` | `bool IsWholesale` | ✅ Đúng |
| `one_time_product` | boolean | `BOOLEAN DEFAULT FALSE` | `bool OneTimeProduct` | ✅ Đúng |

### 2. Order Fields

| Field | API Type | Database Type | Entity Type | Status |
|-------|----------|---------------|-------------|--------|
| `id` | integer | `TEXT UNIQUE` | `string PancakeId` | ✅ Đúng (FlexibleStringConverter) |
| `system_id` | integer | `INTEGER` | `int? SystemId` | ✅ Đúng |
| `shop_id` | integer | `INTEGER` | `int? ShopId` | ✅ Đúng |
| `status` | integer | `INTEGER` | `int? Status` | ✅ Đúng |
| `printing_count` | integer | `INTEGER DEFAULT 0` | `int PrintingCount` | ✅ Đúng (mapping: `?? 0`) |
| `custom_id` | string | `TEXT` | `string? CustomId` | ✅ Đúng (nullable) |
| `note_print` | string | `TEXT` | `string? NotePrint` | ✅ Đúng (nullable) |
| `order_returned_ids` | string | `TEXT` | `string? OrderReturnedIds` | ✅ Đúng (nullable) |
| `shopify_order_id` | string | `TEXT` | `string? ShopifyOrderId` | ✅ Đúng (mới thêm) |
| `shopify_draft_order_id` | string | `TEXT` | `string? ShopifyDraftOrderId` | ✅ Đúng (mới thêm) |
| `shopify_abandon_checkout_id` | integer | `INTEGER` | `int? ShopifyAbandonCheckoutId` | ✅ Đúng (mới thêm) |

### 3. Monetary Fields (Tất cả là số nguyên)

| Field | API Type | Database Type | Entity Type | Status |
|-------|----------|---------------|-------------|--------|
| `cash` | integer | `BIGINT` | `long? Cash` | ✅ Đúng |
| `cod` | integer | `BIGINT` | `long? Cod` | ✅ Đúng |
| `total_price` | integer | `BIGINT` | `long? TotalPrice` | ✅ Đúng |
| `total_discount` | integer | `BIGINT` | `long? TotalDiscount` | ✅ Đúng |
| `shipping_fee` | integer | `BIGINT` | `long? ShippingFee` | ✅ Đúng |
| `partner_fee` | integer | `BIGINT` | `long? PartnerFee` | ✅ Đúng |
| `fee_marketplace` | integer | `BIGINT` | `long? FeeMarketplace` | ✅ Đúng |
| `discount` | integer | `BIGINT` | `long? Discount` | ✅ Đúng |
| `tax` | integer | `BIGINT` | `long? Tax` | ✅ Đúng |
| `surcharge` | integer | `BIGINT` | `long? Surcharge` | ✅ Đúng |
| `cost_surcharge` | integer | `BIGINT` | `long? CostSurcharge` | ✅ Đúng |
| `money_to_collect` | integer | `BIGINT` | `long? MoneyToCollect` | ✅ Đúng |

### 4. Boolean Fields (Tất cả có DEFAULT FALSE)

| Field | API Type | Database Type | Entity Type | Mapping | Status |
|-------|----------|---------------|-------------|---------|--------|
| `is_locked` | boolean | `BOOLEAN DEFAULT FALSE` | `bool IsLocked` | `?? false` | ✅ Đúng |
| `is_free_shipping` | boolean | `BOOLEAN DEFAULT FALSE` | `bool IsFreeShipping` | `?? false` | ✅ Đúng |
| `received_at_shop` | boolean | `BOOLEAN DEFAULT FALSE` | `bool ReceivedAtShop` | `?? false` | ✅ Đúng |
| `customer_pay_fee` | boolean | `BOOLEAN DEFAULT FALSE` | `bool CustomerPayFee` | `?? false` | ✅ Đúng |
| `duplicated_customer` | boolean | `BOOLEAN DEFAULT FALSE` | `bool DuplicatedCustomer` | `?? false` | ✅ Đúng |
| `duplicated_phone` | boolean | `BOOLEAN DEFAULT FALSE` | `bool DuplicatedPhone` | `?? false` | ✅ Đúng |

### 5. DateTime Fields (Tất cả là TIMESTAMP)

| Field | API Type | Database Type | Entity Type | Status |
|-------|----------|---------------|-------------|--------|
| `inserted_at` | date-time | `TIMESTAMP` | `DateTime? InsertedAt` | ✅ Đúng |
| `updated_at` | date-time | `TIMESTAMP` | `DateTime? UpdatedAt` | ✅ Đúng |
| `last_update_status_at` | date-time | `TIMESTAMP` | `DateTime? LastUpdateStatusAt` | ✅ Đúng |
| `estimate_delivery_date` | date-time | `TIMESTAMP` | `DateTime? EstimateDeliveryDate` | ✅ Đúng |
| `paid_at` | date-time | `TIMESTAMP` | `DateTime? PaidAt` | ✅ Đúng |
| `picked_up_at` | date-time | `TIMESTAMP` | `DateTime? PickedUpAt` | ✅ Đúng |
| `time_assign_care` | date-time | `TIMESTAMP` | `DateTime? TimeAssignCare` | ✅ Đúng |
| `time_assign_seller` | date-time | `TIMESTAMP` | `DateTime? TimeAssignSeller` | ✅ Đúng |
| `time_assign_marketer` | date-time | `TIMESTAMP` | `DateTime? TimeAssignMarketer` | ✅ Đúng |
| `time_send_partner` | date-time | `TIMESTAMP` | `DateTime? TimeSendPartner` | ✅ Đúng |

## 📝 Các thay đổi đã thực hiện

1. ✅ **returned_count**: Đổi từ `int` (non-nullable) sang `int?` (nullable) trong Entity
2. ✅ **measure_group_id**: Sửa mapping từ `int?` (Model) sang `long?` (Entity) với cast an toàn
3. ✅ **SQL Schema**: Bỏ `DEFAULT 0` cho các trường nullable trong `order_items`
4. ✅ **Shopify fields**: Thêm `shopify_order_id`, `shopify_draft_order_id`, `shopify_abandon_checkout_id` vào Model, Entity và SQL schema
5. ✅ **Migration script**: Cập nhật để thêm các trường Shopify và fix data types

## 🎯 Kết luận

Tất cả các kiểu dữ liệu đã được format đúng theo tài liệu API:
- ✅ Integer fields → INTEGER/BIGINT (nullable)
- ✅ Monetary fields → BIGINT (số nguyên, không có decimal)
- ✅ Boolean fields → BOOLEAN với DEFAULT FALSE
- ✅ String fields → TEXT (nullable)
- ✅ DateTime fields → TIMESTAMP (nullable)
- ✅ ID fields → TEXT (có thể là string hoặc number từ API)

Không còn vấn đề về format kiểu dữ liệu. Dữ liệu sẽ được lưu đúng và không bị null khi sync.

