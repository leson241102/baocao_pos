# Logic Tính Toán Các Cột Trong Database

Tài liệu này mô tả chi tiết cách tính toán các cột được tính (calculated columns) trong hệ thống.

---

## 📊 1. `customers.lt_real` - Số Lần Mua Thực Tế Thuộc Combo

### Mục đích
Đếm số lần mua thành công của khách hàng thuộc combo (LT thực tế).

### Cách tính

**Bước 1: Lấy tất cả orders của customer**
```sql
SELECT * FROM orders 
WHERE customer_id = @customerId 
  AND status = 3  -- Chỉ đơn đã nhận
ORDER BY inserted_at
```

**Bước 2: Cộng dồn theo `orders.lt_type` (đơn `status = 3`)**
- Với mỗi order của khách có `status = 3` (đã nhận):
  - `lt_type = 'FULL'` → `lt_real += 1`
  - `lt_type = 'HALF'` → `lt_real += 0.5`
  - `lt_type = 'ODD'` hoặc `NULL` → không cộng
- Giá trị `lt_type` cần đã được tính trước (ví dụ `POST /api/reports/calculate-lt-type-for-all-orders` hoặc khi xem chi tiết đơn).

### Ví dụ (theo `lt_type` trên từng đơn `status = 3`)
- Đơn 1: `lt_type = FULL` → `lt_real = 1`
- Đơn 2: `lt_type = ODD` → `lt_real = 1` (không tăng)
- Đơn 3: `lt_type = FULL` → `lt_real = 2`
- Đơn 4: `lt_type = HALF` → `lt_real = 2.5`

### Code Location
- Method: `CalculateAndUpdateLtReal(string customerId)`
- File: `ReportsControllerMariaDB.cs` (line ~3739)

---

## 📊 2. `orders.lt_type` - Loại LT Của Đơn Hàng

### Mục đích
Xác định đơn hàng thuộc loại LT nào: FULL (LT), HALF (LT 1/2), hoặc ODD (LT Lẻ).

### Cách tính

**Logic ưu tiên (theo thứ tự):**

1. **FULL (LT)**: 
   - Kiểm tra xem đơn có thỏa mãn combo từ bảng `combo` không
   - Nếu có → `lt_type = 'FULL'`

2. **HALF (LT 1/2)**:
   - Nếu không thuộc combo LT, kiểm tra xem có thỏa mãn combo từ bảng `combo1_2` không
   - Nếu có → `lt_type = 'HALF'`

3. **ODD (LT Lẻ)**:
   - Nếu không thuộc combo nào → `lt_type = 'ODD'`
   - Hoặc nếu không có order_items → `lt_type = 'ODD'`

### Khi nào được tính
- Tự động tính khi gọi API `GetOrderDetails` (nếu `lt_type` là NULL)
- Tự động tính khi sync orders từ POS (trong `SyncService`)
- Có thể tính lại bằng endpoint `/api/reports/calculate-lt-type`

### Code Location
- Method: `GetOrderDetails` (line ~2850-3066)
- Method: `SyncService.CalculateLtTypeForOrders` (line ~4080-4132)

---

## 📊 3. LT1, LT2, LT3, LT4 - Số Khách Hàng Ở Mỗi Mức LT

### Mục đích
Đếm số khách hàng đã đạt đến mức LT tương ứng.

### Cách tính

**Dựa trên `customers.lt_real`:**

```csharp
if (ltReal >= 1) lt1++;  // LT1 = số khách có lt_real >= 1
if (ltReal >= 2) lt2++;  // LT2 = số khách có lt_real >= 2
if (ltReal >= 3) lt3++;  // LT3 = số khách có lt_real >= 3
if (ltReal >= 4) lt4++;  // LT4 = số khách có lt_real >= 4
```

### Ví dụ
- Khách A: `lt_real = 1` → đếm vào LT1
- Khách B: `lt_real = 2` → đếm vào LT1 và LT2
- Khách C: `lt_real = 3` → đếm vào LT1, LT2, và LT3
- Khách D: `lt_real = 4` → đếm vào LT1, LT2, LT3, và LT4

### Code Location
- Method: `GetPerformanceReport` (line ~1063-1071)

---

## 📊 4. LT Lẻ - Đơn Hàng Không Thuộc Combo

### Mục đích
Đếm số đơn hàng không thuộc combo nào (LT lẻ).

### Cách tính

**Cách 1: Từ `orders.lt_type`**
```csharp
var ltLe = orders.Count(o => o.LtType == "ODD" && o.Status == 3 && !o.Tick);
```

**Cách 2: Công thức**
```
LT Lẻ = Tổng đơn hàng - LT1 - LT2 - LT3 - LT4
```

### Điều kiện
- Chỉ đếm đơn có `status = 3` (Đã nhận)
- Chỉ đếm đơn có `tick = 0` (chưa được gộp vào LT)

### Code Location
- Method: `GetPerformanceReport` (line ~451-452)

---

## 📊 5. LT 1/2 - Đơn Hàng Thuộc Combo 1/2

### Mục đích
Đếm số đơn hàng thuộc combo LT 1/2.

### Cách tính

```csharp
var lt12 = orders.Count(o => o.LtType == "HALF" && o.Status == 3 && !o.Tick);
```

### Điều kiện
- Chỉ đếm đơn có `status = 3` (Đã nhận)
- Chỉ đếm đơn có `tick = 0` (chưa được gộp vào LT)
- Đơn phải có `lt_type = 'HALF'` (thỏa mãn combo từ bảng `combo1_2`)

### Code Location
- Method: `GetPerformanceReport` (line ~454-455)

---

## 📊 6. Đơn Hàng - Tổng Số Đơn Hàng

### Mục đích
Đếm tổng số đơn hàng đã nhận.

### Cách tính

```csharp
var totalOrders = orders.Count(o => o.Status == 3);
```

### Điều kiện
- Chỉ đếm đơn có `status = 3` (Đã nhận)
- Không filter theo `tick` (tính cả đơn đã gộp vào LT)

---

## 🔄 Flow Tính Toán Tổng Quan

### Khi Sync Orders Từ POS
1. Sync orders vào database
2. Tự động tính `orders.lt_type` cho mỗi order
3. Lưu `lt_type` vào database

### Khi Tính Báo Cáo
1. Load tất cả customers
2. Kiểm tra `customers.lt_real`:
   - Nếu NULL → tự động tính (tối đa 50 customers mỗi lần)
   - Nếu có giá trị → dùng trực tiếp
3. Tính LT1, LT2, LT3, LT4 dựa trên `lt_real`
4. Tính LT Lẻ và LT 1/2 dựa trên `orders.lt_type`

### Khi Gộp Đơn Vào LT
1. User chọn đơn và chọn mức LT (1, 2, 3, 4)
2. Set `orders.tick = 1` cho các đơn đã chọn
3. Tính lại `customers.lt_real` cho customer
4. Cập nhật `lt_real` vào database

---

## 📝 Lưu Ý Quan Trọng

### `customers.lt_real`
- **Chỉ tính combo LT** (bảng `combo`), không tính combo 1/2
- **Combo 1/2 đặc biệt**: Nếu trong cùng tháng có >= 2 đơn thuộc combo 1/2 → +1 vào `lt_real`
- Được tính lại khi:
  - Gộp đơn vào LT
  - Gọi endpoint `/api/reports/calculate-lt-real-for-all-customers`

### `orders.lt_type`
- **Ưu tiên**: LT → LT 1/2 → ODD
- Được tính tự động khi:
  - Sync orders từ POS
  - Gọi API `GetOrderDetails` (nếu NULL)
- Có thể tính lại bằng endpoint `/api/reports/calculate-lt-type`

### LT1, LT2, LT3, LT4
- **Dựa trên `lt_real`**, không phải số lần mua tổng
- Một khách có thể đếm vào nhiều mức (ví dụ: `lt_real = 3` → đếm vào LT1, LT2, LT3)

### LT Lẻ và LT 1/2
- **Dựa trên `orders.lt_type`**
- Chỉ đếm đơn có `status = 3` và `tick = 0`

---

## 🔍 Kiểm Tra Combo Matching

### Logic `CheckOrderMatchesCombo`

**Bước 1: Đếm số lượng sản phẩm trong order**
```csharp
var productQuantities = orderItems
    .GroupBy(oi => new { oi.ProductId, oi.VariationId })
    .ToDictionary(g => g.Key, g => g.Sum(oi => oi.Quantity));
```

**Bước 2: Kiểm tra từng combo**
- Với mỗi combo, kiểm tra từng sản phẩm trong combo:
  - Nếu có `variation_id`: kiểm tra theo cả `product_id` và `variation_id`
  - Nếu không có `variation_id`: tổng tất cả variations của product
  - Kiểm tra số lượng: `availableQuantity >= requiredQuantity`

**Bước 3: Kiểm tra nhóm thuốc thay thế**
- Nếu chưa đủ số lượng, tìm nhóm substitution có chứa sản phẩm combo
- Kiểm tra xem order có sản phẩm nào trong nhóm với số lượng đủ không
- Tính tương đương dựa trên `quantity` trong nhóm

**Bước 4: Kết luận**
- Nếu tất cả sản phẩm trong combo đều đủ → order thỏa mãn combo

### Code Location
- Method: `CheckOrderMatchesCombo` (line ~3155)
- Method: `CheckOrderMatchesComboWithSubstitutionGroups` (line ~3175)

---

## 📌 Tóm Tắt Nhanh

| Cột | Cách Tính | Dựa Trên |
|-----|-----------|----------|
| `customers.lt_real` | Đếm số lần mua thuộc combo LT + combo 1/2 (>=2 đơn/tháng) | `orders` + `order_items` + `combo` |
| `orders.lt_type` | Kiểm tra combo LT → combo 1/2 → ODD | `order_items` + `combo`/`combo1_2` |
| **LT1** | Số khách có `lt_real >= 1` | `customers.lt_real` |
| **LT2** | Số khách có `lt_real >= 2` | `customers.lt_real` |
| **LT3** | Số khách có `lt_real >= 3` | `customers.lt_real` |
| **LT4** | Số khách có `lt_real >= 4` | `customers.lt_real` |
| **LT Lẻ** | Số đơn có `lt_type = 'ODD'` | `orders.lt_type` |
| **LT 1/2** | Số đơn có `lt_type = 'HALF'` | `orders.lt_type` |

