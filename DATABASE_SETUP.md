# Hướng dẫn Tạo Database và Bảng

## 🎯 Mục tiêu

Tạo database PostgreSQL và các bảng để lưu trữ dữ liệu từ Pancake POS trước khi đồng bộ.

## 📋 Các bảng sẽ được tạo

1. **orders** - Đơn hàng (với đầy đủ thông tin từ API)
2. **order_items** - Chi tiết sản phẩm trong đơn
3. **customers** - Khách hàng
4. **customer_addresses** - Địa chỉ khách hàng
5. **products** - Sản phẩm (nếu sync products)
6. **sync_logs** - Log quá trình sync

## 🚀 Cách 1: Dùng Script SQL (Khuyến nghị)

### Bước 1: Tạo database

```sql
-- Kết nối với PostgreSQL bằng user postgres
psql -U postgres

-- Tạo database
CREATE DATABASE pancake_sync;
```

### Bước 2: Chạy script SQL

#### Windows:
```bash
cd scripts
create_database.bat
```

#### Linux/Mac:
```bash
cd scripts
chmod +x create_database.sh
./create_database.sh
```

#### Hoặc chạy trực tiếp:
```bash
psql -U postgres -d pancake_sync -f scripts/create_database.sql
```

## 🚀 Cách 2: Dùng .NET Command

```bash
# Tạo database và bảng tự động
dotnet run --project src/PancakeSync.Console -- --create-db
```

Lệnh này sẽ:
- Đọc cấu hình từ `appsettings.json`
- Tự động tạo database nếu chưa có
- Tạo tất cả các bảng với đầy đủ columns

## 📊 Cấu trúc Bảng Chi Tiết

### Bảng `orders`

Lưu trữ **TẤT CẢ** thông tin đơn hàng từ Pancake API:

**Columns chính:**
- `pancake_id` (UNIQUE) - ID từ Pancake
- `status`, `status_name` - Trạng thái đơn
- `customer_id`, `shop_customer_id` - Thông tin khách hàng
- `total_price`, `total_discount`, `discount` - Giá trị đơn hàng
- `cash`, `cod`, `transfer_money` - Thông tin thanh toán
- `shipping_fee`, `partner_fee` - Phí vận chuyển
- `inserted_at`, `updated_at` - Thời gian
- `synced_at` - Thời gian sync

**JSONB columns** (PostgreSQL) cho nested objects:
- `activated_combo_products` - Combo sản phẩm
- `activated_promotion_advances` - Khuyến mãi
- `additional_info` - Thông tin bổ sung
- `items` - Danh sách sản phẩm (chi tiết)
- `shipping_address` - Địa chỉ giao hàng
- `partner` - Thông tin đơn vị vận chuyển
- `histories` - Lịch sử đơn hàng
- `status_history` - Lịch sử trạng thái
- Và nhiều fields khác...

### Bảng `order_items`

Lưu chi tiết từng sản phẩm trong đơn:
- `order_id` (FK) - Liên kết với orders
- `product_id`, `variation_id` - Thông tin sản phẩm
- `quantity`, `returned_count` - Số lượng
- `discount_each_product` - Giảm giá
- `variation_info` (JSONB) - Thông tin biến thể

### Bảng `customers`

Lưu thông tin khách hàng:
- `pancake_id` (UNIQUE) - ID từ Pancake
- `name`, `fb_id` - Thông tin cơ bản
- `phone_numbers[]`, `emails[]` - Mảng số điện thoại và email
- `order_count`, `succeed_order_count` - Thống kê
- `purchased_amount` - Tổng giá trị mua
- `last_order_at` - Đơn hàng cuối
- `notes` (JSONB), `tags[]` - Ghi chú và thẻ

### Bảng `customer_addresses`

Lưu địa chỉ khách hàng:
- `customer_id` (FK) - Liên kết với customers
- `full_address`, `address` - Địa chỉ
- `province_id`, `district_id`, `commune_id` - Mã địa chỉ
- `full_name`, `phone_number` - Người nhận

## ✅ Kiểm tra sau khi tạo

```sql
-- Kết nối vào database
psql -U postgres -d pancake_sync

-- Xem danh sách bảng
\dt

-- Xem cấu trúc bảng orders
\d orders

-- Đếm số bảng
SELECT COUNT(*) FROM information_schema.tables 
WHERE table_schema = 'public';
```

Bạn sẽ thấy 6 bảng:
- orders
- order_items
- customers
- customer_addresses
- products
- sync_logs

## 🔍 Xem Indexes

```sql
-- Xem tất cả indexes
SELECT tablename, indexname, indexdef 
FROM pg_indexes 
WHERE schemaname = 'public'
ORDER BY tablename, indexname;
```

## 📝 Lưu ý

1. **Database phải được tạo trước** khi chạy sync
2. Script SQL sử dụng `CREATE TABLE IF NOT EXISTS` nên an toàn chạy nhiều lần
3. Các bảng sử dụng **JSONB** (PostgreSQL) để lưu nested objects - rất linh hoạt
4. Unique index trên `pancake_id` đảm bảo không duplicate
5. Foreign keys đảm bảo tính toàn vẹn dữ liệu

## 🐛 Troubleshooting

### Lỗi: "database does not exist"
→ Tạo database trước:
```sql
CREATE DATABASE pancake_sync;
```

### Lỗi: "permission denied"
→ Đảm bảo user có quyền tạo bảng:
```sql
GRANT ALL PRIVILEGES ON DATABASE pancake_sync TO postgres;
```

### Lỗi: "relation already exists"
→ Bảng đã tồn tại, có thể bỏ qua hoặc xóa và tạo lại:
```sql
DROP TABLE IF EXISTS orders CASCADE;
-- Sau đó chạy lại script
```

## 🎯 Bước tiếp theo

Sau khi tạo database và bảng xong:

1. Kiểm tra cấu hình trong `appsettings.json`
2. Chạy sync lần đầu:
   ```bash
   dotnet run --project src/PancakeSync.Console -- --initial
   ```

