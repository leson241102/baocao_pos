# SƠ ĐỒ DATABASE - MariaDB

## 📊 Tổng Quan

Database sử dụng MariaDB với 11 bảng chính.

---

## 🔗 Relationships Diagram

```
┌─────────────┐
│   orders    │
│─────────────│
│ id (PK)     │──┐
│ customer_id │  │
│ creator_id  │  │
│ lt_type     │  │
└─────────────┘  │
                 │
                 ├──→ ┌─────────────────┐
                 │    │  order_items     │
                 │    │─────────────────│
                 │    │ order_id (FK)    │
                 │    │ product_id (FK)  │──→ ┌──────────────┐
                 │    │ variation_id    │──→ │   products    │
                 │    │ variation_name  │    │──────────────│
                 │    └─────────────────┘    │ id (PK)      │
                 │                             │ name        │
                 │                             │ is_composite│
                 │                             └──────────────┘
                 │                                      │
                 │                                      │
                 │                             ┌──────────────┐
                 │                             │product_vari-│
                 │                             │   ations    │
                 │                             │─────────────│
                 │                             │ id (PK)     │
                 │                             │ product_id  │
                 │                             │ name        │
                 │                             │ is_composite│
                 │                             └──────────────┘
                 │
                 │
┌─────────────┐  │
│  customers │  │
│─────────────│  │
│ id (PK)    │◄─┘
│ name       │
│ lt_real    │
└─────────────┘
      │
      └──→ ┌──────────────────────┐
           │customer_phone_numbers│
           │──────────────────────│
           │ customer_id (FK)     │
           │ phone_number         │
           └──────────────────────┘

┌─────────────┐
│  pos_users  │
│─────────────│
│ id (PK)     │◄─── orders.creator_id
│ name        │◄─── orders.assigning_care_id
└─────────────┘◄─── orders.assigning_seller_id

┌─────────────┐
│    combo    │
│─────────────│
│ id (PK)     │
│ combo_name  │
│ product_id  │──→ products.id
│ variation_id│──→ product_variations.id
│ combo_type  │
└─────────────┘

┌─────────────┐
│  combo1_2   │
│─────────────│
│ id (PK)     │
│ combo_name  │
│ product_id  │──→ products.id
│ variation_id│──→ product_variations.id
└─────────────┘

┌─────────────────────┐
│product_substitutions│
│─────────────────────│
│ id (PK)             │
│ group_id            │
│ group_name          │
│ product_id          │──→ products.id
│ variation_id        │──→ product_variations.id
│ quantity            │
└─────────────────────┘

┌─────────────┐
│ audit_logs  │
│─────────────│
│ id (PK)     │
│ action      │
│ ip_address  │
│ user_agent  │
│ created_at  │
└─────────────┘
```

---

## 📋 Danh Sách Bảng

### 1. `orders` - Đơn hàng
- **PK**: `id` (BIGINT)
- **FK**: `customer_id` → `customers.id`, `creator_id` → `pos_users.id`
- **Cột quan trọng**: `lt_type` (FULL/HALF/ODD), `shipping_full_name`, `shipping_phone_number`, `tick`

### 2. `order_items` - Chi tiết đơn hàng
- **PK**: `id` (BIGINT)
- **FK**: `order_id` → `orders.id`, `product_id` → `products.id`, `variation_id` → `product_variations.id`
- **Cột quan trọng**: `variation_name` (backup nếu không có variation_id)

### 3. `products` - Sản phẩm
- **PK**: `id` (VARCHAR(64))
- **Cột quan trọng**: `name`, `is_composite` (0/1)

### 4. `product_variations` - Biến thể sản phẩm
- **PK**: `id` (VARCHAR(64))
- **FK**: `product_id` → `products.id`
- **Cột quan trọng**: `name` (đã bao gồm cả tên sản phẩm), `is_composite` (0/1)

### 5. `customers` - Khách hàng
- **PK**: `id` (VARCHAR(64))
- **Cột quan trọng**: `name`, `lt_real` (số lần mua thực tế thuộc combo)

### 6. `customer_phone_numbers` - Số điện thoại khách hàng
- **PK**: `id` (BIGINT)
- **FK**: `customer_id` → `customers.id`

### 7. `pos_users` - Nhân viên
- **PK**: `id` (VARCHAR(64))
- **Cột quan trọng**: `name`

### 8. `combo` - Cấu hình LT
- **PK**: `id` (BIGINT)
- **FK**: `product_id` → `products.id`, `variation_id` → `product_variations.id`
- **Cột quan trọng**: `combo_name` (group theo), `combo_type` (LT/LT_1_2)

### 9. `combo1_2` - Cấu hình LT 1/2
- **PK**: `id` (BIGINT)
- **FK**: `product_id` → `products.id`, `variation_id` → `product_variations.id`
- **Cột quan trọng**: `combo_name` (group theo)

### 10. `product_substitutions` - Nhóm thuốc thay thế
- **PK**: `id` (BIGINT)
- **FK**: `product_id` → `products.id`, `variation_id` → `product_variations.id`
- **Cột quan trọng**: `group_id`, `group_name`, `quantity` (quy đổi)

### 11. `audit_logs` - Log hoạt động
- **PK**: `id` (BIGINT)
- **Cột quan trọng**: `action`, `ip_address`, `user_agent`, `created_at`

---

## 🔄 Mapping để lấy tên sản phẩm

**Chain 1 (qua variation_id):**
```
orders.id → order_items.order_id → order_items.variation_id → product_variations.id → product_variations.name
```

**Chain 2 (qua product_id):**
```
orders.id → order_items.order_id → order_items.product_id → products.id → products.name
```

**Chain 3 (backup):**
```
order_items.variation_name (trực tiếp từ DB)
```

**Logic ưu tiên:**
1. variation_id → product_variations.name
2. product_id → products.name
3. variation_name (backup)
4. "Sản phẩm không xác định" (fallback)

---

## 📝 Notes

- `bigint(20)` trong MariaDB = `long` trong C#
- `varchar(64)` cho UUIDs từ POS
- `decimal(18,4)` cho giá tiền
- `lt_type` là ENUM: 'FULL', 'HALF', 'ODD'
- `tick` là TINYINT(1) = boolean (0/1)
- `is_composite` là INT (0/1), NULL = không hiển thị

