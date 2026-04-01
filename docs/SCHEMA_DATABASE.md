# Database Schema - MariaDB

Tài liệu này mô tả cấu trúc database hiện tại của hệ thống Pancake Sync.

## Tổng Quan

Database sử dụng MariaDB với các bảng chính:
- **orders**: Đơn hàng
- **order_items**: Chi tiết đơn hàng
- **products**: Sản phẩm
- **product_variations**: Biến thể sản phẩm
- **customers**: Khách hàng
- **customer_phone_numbers**: Số điện thoại khách hàng
- **pos_users**: Nhân viên
- **combo**: Cấu hình LT (Liệu trình)
- **combo1_2**: Cấu hình LT 1/2
- **product_substitutions**: Nhóm thuốc thay thế
- **audit_logs**: Log hoạt động người dùng

---

## 1. Bảng `orders` (Đơn hàng)

**Mục đích**: Lưu trữ thông tin đơn hàng từ POS

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) UNSIGNED | Primary Key nội bộ (khớp API khi cần). |
| `order_code` | VARCHAR(64) | **Mã đơn hiển thị / đối chiếu POS** (OrderSn); sync, báo cáo, tìm kiếm ưu tiên cột này. |
| `shop_id` | BIGINT(20) | ID cửa hàng |
| `customer_id` | VARCHAR(64) | FK → `customers.id` |
| `creator_id` | VARCHAR(64) | FK → `pos_users.id` (Người tạo đơn) |
| `assigning_care_id` | VARCHAR(64) | FK → `pos_users.id` (Người chăm sóc) |
| `assigning_seller_id` | VARCHAR(64) | FK → `pos_users.id` (Người bán) |
| `status` | INT | Trạng thái đơn hàng (3 = Đã nhận) |
| `status_name` | VARCHAR(64) | Tên trạng thái |
| `sub_status` | VARCHAR(64) | Trạng thái phụ |
| `total_price` | DECIMAL(18,4) | Tổng tiền |
| `shipping_fee` | DECIMAL(18,4) | Phí vận chuyển |
| `cod` | DECIMAL(18,4) | Tiền COD |
| `money_to_collect` | DECIMAL(18,4) | Tiền cần thu |
| `total_discount` | DECIMAL(18,4) | Tổng giảm giá |
| `tax` | DECIMAL(18,4) | Thuế |
| `order_sources` | INT | Nguồn đơn hàng |
| `order_sources_name` | VARCHAR(64) | Tên nguồn đơn hàng (zalo, ...) |
| `conversation_id` | VARCHAR(255) | ID cuộc trò chuyện |
| `warehouse_id` | VARCHAR(64) | ID kho |
| `inserted_at` | DATETIME | Thời gian tạo đơn |
| `updated_at` | DATETIME | Thời gian cập nhật |
| `time_assign_care` | DATETIME | Thời gian gán người chăm sóc |
| `time_assign_seller` | DATETIME | Thời gian gán người bán |
| `lt_type` | VARCHAR(10) | Loại LT: 'FULL', 'HALF', 'ODD' |
| `shipping_full_name` | VARCHAR(255) | Tên khách hàng (từ thông tin giao hàng) |
| `shipping_phone_number` | VARCHAR(20) | SĐT khách hàng (từ thông tin giao hàng) |
| `tick` | TINYINT(1) | Đánh dấu đơn hàng (0/1) |

**Relationships**:
- `orders.customer_id` → `customers.id`
- `orders.creator_id` → `pos_users.id`
- `orders.id` → `order_items.order_id`

---

## 2. Bảng `order_items` (Chi tiết đơn hàng)

**Mục đích**: Lưu trữ chi tiết sản phẩm trong đơn hàng

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) UNSIGNED | Primary Key - ID từ POS item id |
| `order_id` | BIGINT(20) UNSIGNED | FK → `orders.id` |
| `product_id` | VARCHAR(64) | FK → `products.id` |
| `variation_id` | VARCHAR(64) | FK → `product_variations.id` (có thể NULL) |
| `variation_name` | VARCHAR(512) | Tên biến thể (backup nếu không có variation_id) |
| `quantity` | INT | Số lượng |
| `retail_price` | DECIMAL(18,4) | Giá bán lẻ |
| `total_discount` | DECIMAL(18,4) | Tổng giảm giá |

**Relationships**:
- `order_items.order_id` → `orders.id`
- `order_items.product_id` → `products.id`
- `order_items.variation_id` → `product_variations.id`

**Lưu ý**: 
- Nếu không có `variation_id`, có thể dùng `variation_name` hoặc join với `products` qua `product_id`

---

## 3. Bảng `products` (Sản phẩm)

**Mục đích**: Lưu trữ thông tin sản phẩm

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | VARCHAR(64) | Primary Key - UUID từ POS |
| `shop_id` | BIGINT(20) | ID cửa hàng |
| `name` | VARCHAR(512) | Tên sản phẩm |
| `display_id` | VARCHAR(64) | ID hiển thị |
| `created_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |
| `is_composite` | INT | 0 = không phải composite, 1 = composite |

**Relationships**:
- `products.id` → `product_variations.product_id`
- `products.id` → `order_items.product_id`

**Lưu ý**: 
- Chỉ hiển thị sản phẩm có `is_composite = 0` trong combo configuration

---

## 4. Bảng `product_variations` (Biến thể sản phẩm)

**Mục đích**: Lưu trữ biến thể của sản phẩm (size, màu, ...)

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | VARCHAR(64) | Primary Key |
| `product_id` | VARCHAR(64) | FK → `products.id` |
| `shop_id` | BIGINT(20) | ID cửa hàng |
| `name` | VARCHAR(512) | Tên biến thể (đã bao gồm cả tên sản phẩm) |
| `retail_price` | DECIMAL(18,4) | Giá bán lẻ |
| `created_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |
| `is_composite` | INT | 0 = không phải composite, 1 = composite |

**Relationships**:
- `product_variations.product_id` → `products.id`
- `product_variations.id` → `order_items.variation_id`

**Lưu ý**: 
- Chỉ hiển thị variation có `is_composite = 0` trong combo configuration
- `name` đã bao gồm cả tên sản phẩm và biến thể

---

## 5. Bảng `customers` (Khách hàng)

**Mục đích**: Lưu trữ thông tin khách hàng

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | VARCHAR(64) | Primary Key - UUID từ POS |
| `shop_id` | BIGINT(20) | ID cửa hàng |
| `name` | VARCHAR(255) | Tên khách hàng |
| `fb_id` | VARCHAR(128) | Facebook ID |
| `gender` | VARCHAR(16) | Giới tính |
| `inserted_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |
| `lt_real` | DECIMAL(10,2) | LT máy tính — số lần mua thực tế thuộc combo (có thể 0.5) |
| `lt_tay` | DECIMAL(10,2) | LT người nhập (đối soát màn Check LT Real) — nullable |
| `note` | TEXT | Ghi chú đối soát LT do người dùng nhập — nullable |

**Relationships**:
- `customers.id` → `orders.customer_id`
- `customers.id` → `customer_phone_numbers.customer_id`

**Lưu ý**: 
- `lt_real` được tính toán dựa trên số lần mua thành công thuộc combo
- LT1 = `lt_real >= 1`, LT2 = `lt_real >= 2`, LT3 = `lt_real >= 3`, LT4 = `lt_real >= 4`
- `lt_tay` và `note` do người dùng cập nhật trên màn **Check LT Real Customer** (API `PUT /api/reports/customer/{customerId}/check-lt-real`)

---

## 6. Bảng `customer_phone_numbers` (Số điện thoại khách hàng)

**Mục đích**: Lưu trữ số điện thoại của khách hàng (1 khách có thể có nhiều SĐT)

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) | Primary Key - Auto Increment |
| `customer_id` | VARCHAR(64) | FK → `customers.id` |
| `phone_number` | VARCHAR(20) | Số điện thoại |
| `is_primary` | BOOLEAN | SĐT chính (0/1) |
| `created_at` | DATETIME | Thời gian tạo |

**Relationships**:
- `customer_phone_numbers.customer_id` → `customers.id`

---

## 7. Bảng `pos_users` (Nhân viên)

**Mục đích**: Lưu trữ thông tin nhân viên

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | VARCHAR(64) | Primary Key - UUID từ POS |
| `name` | VARCHAR(255) | Tên nhân viên |
| `email` | VARCHAR(255) | Email |
| `fb_id` | VARCHAR(64) | Facebook ID |
| `phone_number` | VARCHAR(20) | Số điện thoại |
| `avatar_url` | VARCHAR(1024) | URL avatar |
| `created_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |

**Relationships**:
- `pos_users.id` → `orders.creator_id`
- `pos_users.id` → `orders.assigning_care_id`
- `pos_users.id` → `orders.assigning_seller_id`

---

## 8. Bảng `combo` (Cấu hình LT)

**Mục đích**: Lưu trữ cấu hình combo cho tính LT (Liệu trình)

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) | Primary Key - Auto Increment |
| `combo_name` | VARCHAR(255) | Tên combo |
| `product_id` | VARCHAR(64) | FK → `products.id` |
| `variation_id` | VARCHAR(64) | FK → `product_variations.id` |
| `product_name` | VARCHAR(512) | Tên sản phẩm (backup) |
| `unit_price` | DECIMAL(18,4) | Giá đơn vị |
| `quantity` | INT | Số lượng tối thiểu |
| `amount` | DECIMAL(18,4) | Thành tiền |
| `combo_price` | DECIMAL(18,4) | Giá combo |
| `combo_type` | VARCHAR(10) | Loại combo: 'LT' hoặc 'LT_1_2' |
| `created_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |

**Relationships**:
- `combo.product_id` → `products.id`
- `combo.variation_id` → `product_variations.id`

**Lưu ý**: 
- Combo được group theo `combo_name`
- Mỗi combo có thể có nhiều sản phẩm
- Đơn hàng thỏa mãn 1 trong các combo → được tính là 1 LT

---

## 9. Bảng `combo1_2` (Cấu hình LT 1/2)

**Mục đích**: Lưu trữ cấu hình combo cho tính LT 1/2

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) | Primary Key - Auto Increment |
| `combo_name` | VARCHAR(255) | Tên combo |
| `product_id` | VARCHAR(64) | FK → `products.id` |
| `variation_id` | VARCHAR(64) | FK → `product_variations.id` |
| `product_name` | VARCHAR(512) | Tên sản phẩm (backup) |
| `unit_price` | DECIMAL(18,4) | Giá đơn vị |
| `quantity` | INT | Số lượng tối thiểu |
| `amount` | DECIMAL(18,4) | Thành tiền |
| `combo_price` | DECIMAL(18,4) | Giá combo |
| `created_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |

**Relationships**:
- `combo1_2.product_id` → `products.id`
- `combo1_2.variation_id` → `product_variations.id`

**Lưu ý**: 
- Tương tự bảng `combo` nhưng dùng riêng cho tính LT 1/2
- Không có cột `combo_type` (luôn là LT 1/2)

---

## 10. Bảng `product_substitutions` (Nhóm thuốc thay thế)

**Mục đích**: Lưu trữ nhóm thuốc có thể thay thế cho nhau trong combo

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) | Primary Key - Auto Increment |
| `group_id` | BIGINT(20) | ID nhóm thuốc thay thế |
| `group_name` | VARCHAR(255) | Tên nhóm thuốc thay thế |
| `product_id` | VARCHAR(64) | FK → `products.id` |
| `variation_id` | VARCHAR(64) | FK → `product_variations.id` (có thể NULL) |
| `quantity` | INT | Số lượng quy đổi (mặc định 1) |
| `created_at` | DATETIME | Thời gian tạo |
| `updated_at` | DATETIME | Thời gian cập nhật |

**Relationships**:
- `product_substitutions.product_id` → `products.id`
- `product_substitutions.variation_id` → `product_variations.id`

**Lưu ý**: 
- Các thuốc trong cùng một `group_id` có thể thay thế cho nhau
- Ví dụ: Nhóm [A x1, B x1, C x1, D x1] - nếu combo cần A x1, nhưng order có B x1 → vẫn match
- `quantity` dùng để quy đổi: ví dụ "2 Duraject 60 = 1 Rilixetin"

---

## 11. Bảng `audit_logs` (Log hoạt động)

**Mục đích**: Lưu trữ log hoạt động của người dùng

| Cột | Kiểu dữ liệu | Mô tả |
|-----|--------------|-------|
| `id` | BIGINT(20) | Primary Key - Auto Increment |
| `user_id` | VARCHAR(64) | ID người dùng (nếu có) |
| `user_name` | VARCHAR(255) | Tên người dùng (nếu có) |
| `action` | VARCHAR(100) | Hành động: VIEW_REPORT, SAVE_COMBO, XOA_COMBO, ... |
| `resource` | VARCHAR(255) | API endpoint, page name, ... |
| `ip_address` | VARCHAR(45) | Địa chỉ IP (IPv4 hoặc IPv6) |
| `user_agent` | VARCHAR(512) | User Agent (thiết bị, browser) |
| `request_method` | VARCHAR(10) | HTTP Method: GET, POST, PUT, DELETE |
| `request_path` | VARCHAR(512) | Request path |
| `status_code` | INT | HTTP Status Code |
| `status` | VARCHAR(50) | SUCCESS, FAILED, ERROR |
| `error_message` | TEXT | Error message (nếu có) |
| `details` | TEXT | JSON/text details (device, duration, params masked...) |
| `created_at` | DATETIME | Timestamp |

**Lưu ý**: 
- `ip_address` là địa chỉ IP của máy tính (192.168.x.x), không phải MAC address
- MAC address không thể lấy được qua HTTP request

---

## Relationships Summary

### Orders Flow
```
orders.id → order_items.order_id
orders.customer_id → customers.id
orders.creator_id → pos_users.id
```

### Products Flow
```
order_items.product_id → products.id
order_items.variation_id → product_variations.id
product_variations.product_id → products.id
```

### Combo Flow
```
combo.product_id → products.id
combo.variation_id → product_variations.id
combo1_2.product_id → products.id
combo1_2.variation_id → product_variations.id
```

### Substitution Flow
```
product_substitutions.product_id → products.id
product_substitutions.variation_id → product_variations.id
```

---

## Mapping để lấy tên sản phẩm trong Order Details

**Logic ưu tiên:**
1. `order_items.variation_id` → `product_variations.id` → `product_variations.name`
2. `order_items.product_id` → `products.id` → `products.name`
3. `order_items.variation_name` (backup)
4. "Sản phẩm không xác định" (fallback)

**Chain:**
```
orders.id → order_items.order_id → order_items.product_id → products.id → products.name
orders.id → order_items.order_id → order_items.variation_id → product_variations.id → product_variations.name
```

---

## Logic Tính Toán

### LT Real
- Đếm số lần mua thành công (`status = 3`) thuộc combo
- Chỉ đếm nếu đơn hàng thỏa mãn ít nhất 1 combo đã cấu hình
- Lưu vào `customers.lt_real`

### LT Type
- `FULL` (LT): Đơn hàng thỏa mãn combo từ bảng `combo`
- `HALF` (LT 1/2): Đơn hàng thỏa mãn combo từ bảng `combo1_2`
- `ODD` (LT Lẻ): Đơn hàng không thỏa mãn combo nào
- Lưu vào `orders.lt_type`

### LT1, LT2, LT3, LT4
- LT1 = Số khách hàng có `lt_real >= 1`
- LT2 = Số khách hàng có `lt_real >= 2`
- LT3 = Số khách hàng có `lt_real >= 3`
- LT4 = Số khách hàng có `lt_real >= 4`

### LT Lẻ
- LT Lẻ = Tổng đơn hàng - LT1 - LT2 - LT3 - LT4
- Hoặc: Đếm đơn hàng có `lt_type = 'ODD'`

