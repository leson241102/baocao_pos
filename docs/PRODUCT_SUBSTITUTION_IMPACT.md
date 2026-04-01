# Phân Tích Ảnh Hưởng Của Tính Năng Thuốc Thay Thế

## Tổng Quan
Tính năng thuốc thay thế cho phép một sản phẩm trong combo có thể được thay thế bằng một hoặc nhiều sản phẩm khác với tỷ lệ quy đổi tương ứng.

**Ví dụ:**
- Combo yêu cầu: A x1, B x1, C x1
- Substitution: A x1 = D x2
- Order có: D x2, B x1, C x1 → **Vẫn được tính là 1 LT**

## Các Phần Bị Ảnh Hưởng

### 1. **CheckOrderMatchesCombo** ✅ ĐÃ SỬA
- **File**: `src/PancakeSync.Web/Controllers/ReportsControllerMariaDB.cs`
- **Vị trí**: Dòng 3138-3265
- **Thay đổi**: 
  - Thêm logic kiểm tra thuốc thay thế khi không đủ số lượng trực tiếp
  - Load substitutions từ database và truyền vào hàm helper
- **Ảnh hưởng**: Tất cả các nơi gọi hàm này sẽ tự động hỗ trợ thuốc thay thế

### 2. **GetPerformanceReport** ✅ TỰ ĐỘNG ÁP DỤNG
- **File**: `src/PancakeSync.Web/Controllers/ReportsControllerMariaDB.cs`
- **Vị trí**: Dòng 58-1167
- **Ảnh hưởng**: 
  - Tính toán LT1, LT2, LT3, LT4 sẽ tự động sử dụng logic thuốc thay thế
  - Tính toán "LT Lẻ" và "LT 1/2" sẽ tự động sử dụng logic thuốc thay thế
- **Không cần sửa**: Vì đã gọi `CheckOrderMatchesCombo` với substitutions

### 3. **GetOrderDetails** ✅ TỰ ĐỘNG ÁP DỤNG
- **File**: `src/PancakeSync.Web/Controllers/ReportsControllerMariaDB.cs`
- **Vị trí**: Dòng 2411-3074
- **Ảnh hưởng**: 
  - Filter orders theo combo sẽ tự động hỗ trợ thuốc thay thế
  - Tính toán `lt_type` sẽ tự động hỗ trợ thuốc thay thế
- **Không cần sửa**: Vì đã gọi `CheckOrderMatchesCombo` với substitutions

### 4. **CalculateAndUpdateLtReal** (theo `orders.lt_type`)
- **File**: `src/PancakeSync.Web/Controllers/ReportsControllerMariaDB.cs`
- **Ảnh hưởng**: 
  - `LT_Real` được cộng dồn từ `orders.lt_type` (FULL/HALF), không gọi lại `CheckOrderMatchesCombo` trong hàm này.
  - Thuốc thay thế vẫn có hiệu lực **gián tiếp**: miễn là `lt_type` đã được tính đúng (ví dụ `calculate-lt-type-for-all-orders` dùng `CheckOrderMatchesCombo` có substitutions).

### 5. **CalculateLtTypeForAllOrders** ✅ TỰ ĐỘNG ÁP DỤNG
- **File**: `src/PancakeSync.Web/Controllers/ReportsControllerMariaDB.cs`
- **Vị trí**: Dòng 3559-3696
- **Ảnh hưởng**: 
  - Tính toán `lt_type` cho tất cả orders sẽ tự động hỗ trợ thuốc thay thế
- **Không cần sửa**: Vì đã gọi `CheckOrderMatchesCombo` với substitutions

### 6. **SyncService** ⚠️ CẦN KIỂM TRA
- **File**: `src/PancakeSync.Service/SyncService.cs`
- **Vị trí**: Các hàm sync orders và tính toán `lt_type`
- **Ảnh hưởng**: 
  - Nếu `SyncService` có logic tính toán combo riêng, cần kiểm tra và cập nhật
  - Nếu `SyncService` gọi `CheckOrderMatchesCombo` từ controller, sẽ tự động áp dụng
- **Hành động**: Kiểm tra xem `SyncService` có gọi `CheckOrderMatchesCombo` không

### 7. **Database Schema** ✅ ĐÃ TẠO
- **Bảng mới**: `product_substitutions`
- **File SQL**: `scripts/create_product_substitutions_table.sql`
- **Cấu trúc**:
  - `id`: BIGINT AUTO_INCREMENT PRIMARY KEY
  - `source_product_id`: VARCHAR(64) - Thuốc gốc
  - `source_variation_id`: VARCHAR(64) NULL - Biến thể gốc
  - `source_quantity`: INT - Số lượng thuốc gốc
  - `target_product_id`: VARCHAR(64) - Thuốc thay thế
  - `target_variation_id`: VARCHAR(64) NULL - Biến thể thay thế
  - `target_quantity`: INT - Số lượng thuốc thay thế
  - `created_at`, `updated_at`: TIMESTAMP

### 8. **Entity Framework** ✅ ĐÃ TẠO
- **Entity**: `src/PancakeSync.Core/Entities/MariaDB/ProductSubstitution.cs`
- **DbContext**: `src/PancakeSync.Infrastructure/Data/MariaDBSyncDbContext.cs`
- **Đã thêm**: `DbSet<ProductSubstitution> ProductSubstitutions`

### 9. **API Endpoints** ✅ ĐÃ TẠO
- **GET** `/api/reports/product-substitutions` - Lấy danh sách
- **POST** `/api/reports/product-substitutions` - Tạo mới
- **PUT** `/api/reports/product-substitutions/{id}` - Cập nhật
- **DELETE** `/api/reports/product-substitutions/{id}` - Xóa

### 10. **Frontend** ✅ ĐÃ TẠO
- **Component**: `frontend/src/components/ProductSubstitutionConfig.tsx`
- **Route**: `/product-substitutions`
- **Chức năng**: 
  - Hiển thị danh sách thuốc thay thế
  - Thêm/Sửa/Xóa thuốc thay thế
  - Chọn sản phẩm và biến thể từ dropdown

## Logic Tính Toán Thuốc Thay Thế

### Quy Tắc
1. **Kiểm tra trực tiếp trước**: Nếu order có đủ số lượng sản phẩm gốc → OK
2. **Kiểm tra thuốc thay thế**: Nếu thiếu, tìm substitutions và tính số lượng tương đương
3. **Tính toán tỷ lệ**: 
   - Ví dụ: Combo cần A x1, Substitution: A x1 = D x2
   - Nếu order có D x2 → tương đương A x1 → OK

### Ví Dụ Cụ Thể

#### Ví dụ 1: Thay thế đơn giản
- **Combo**: A x1, B x1, C x1
- **Substitution**: A x1 = D x2
- **Order**: D x2, B x1, C x1
- **Kết quả**: ✅ Match combo (D x2 thay thế A x1)

#### Ví dụ 2: Thay thế với số lượng lớn
- **Combo**: A x2, B x1
- **Substitution**: A x1 = D x3
- **Order**: D x6, B x1
- **Kết quả**: ✅ Match combo (D x6 = A x2)

#### Ví dụ 3: Có cả gốc và thay thế
- **Combo**: A x2, B x1
- **Substitution**: A x1 = D x3
- **Order**: A x1, D x3, B x1
- **Kết quả**: ✅ Match combo (A x1 + D x3 = A x2)

## Các Trường Hợp Đặc Biệt

### 1. Nhiều Substitutions cho cùng Source
- **Hiện tại**: Chỉ tính substitution đầu tiên match
- **Có thể cải thiện**: Tính tất cả substitutions và lấy tổng

### 2. Substitution với Variation
- **Hỗ trợ**: Có thể cấu hình substitution cho cả variation cụ thể
- **Logic**: Nếu combo yêu cầu variation cụ thể, chỉ substitution có cùng variation mới được tính

### 3. Performance
- **Hiện tại**: Load substitutions mỗi lần gọi `CheckOrderMatchesCombo`
- **Có thể cải thiện**: Cache substitutions ở class level hoặc truyền vào như parameter

## Hướng Dẫn Sử Dụng

### 1. Tạo Bảng Database
```sql
-- Chạy script
source scripts/create_product_substitutions_table.sql;
```

### 2. Cấu Hình Thuốc Thay Thế
1. Truy cập: `http://localhost:5173/product-substitutions`
2. Nhấn "Thêm Thuốc Thay Thế"
3. Chọn thuốc gốc, số lượng, thuốc thay thế, số lượng
4. Lưu

### 3. Kiểm Tra
- Sau khi cấu hình, tất cả tính toán combo sẽ tự động sử dụng substitutions
- Không cần restart backend (chỉ cần reload frontend)

## Lưu Ý

1. **Substitutions chỉ áp dụng khi thiếu số lượng**: Nếu order có đủ số lượng gốc, không cần tính substitution
2. **Substitutions không đệ quy**: Không hỗ trợ A = B, B = C → A = C
3. **Substitutions không hai chiều**: Phải cấu hình riêng cho mỗi chiều (A = B và B = A)
4. **Performance**: Nếu có nhiều substitutions, có thể ảnh hưởng performance. Cân nhắc cache hoặc optimize query.

