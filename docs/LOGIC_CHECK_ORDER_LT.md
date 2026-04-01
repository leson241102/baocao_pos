# Logic Kiểm Tra Đơn Hàng Có Thuộc Liệu Trình

## Tổng Quan

Hệ thống kiểm tra xem một đơn hàng có thỏa mãn điều kiện của một combo (liệu trình) hay không, với hỗ trợ **nhóm thuốc thay thế**.

## Flow Kiểm Tra

### Bước 1: Load Dữ Liệu
```csharp
// Load tất cả substitution groups từ database
var substitutions = _dbContext.ProductSubstitutions.ToList();

// Group theo group_id để tạo các nhóm thuốc thay thế
var substitutionGroups = substitutions
    .GroupBy(s => s.GroupId)  // Group theo group_id (bigint)
    .ToList();
```

### Bước 2: Đếm Số Lượng Sản Phẩm Trong Đơn Hàng
```csharp
// Đếm số lượng theo product_id và variation_id
var productQuantities = orderItems
    .GroupBy(oi => new { 
        ProductId = oi.ProductId!, 
        VariationId = oi.VariationId ?? string.Empty 
    })
    .ToDictionary(g => g.Key, g => g.Sum(oi => oi.Quantity));
```

**Ví dụ:**
- Đơn hàng có: A x2, B x1, C x3
- `productQuantities` = { {A, ""}: 2, {B, ""}: 1, {C, ""}: 3 }

### Bước 3: Kiểm Tra Từng Combo

Với mỗi combo được cấu hình:

#### 3.1. Kiểm Tra Số Lượng Trực Tiếp
```csharp
// Combo cần: A x1, B x1
// Kiểm tra xem đơn hàng có đủ A và B không
foreach (var comboProduct in combo.Products)
{
    int requiredQuantity = comboProduct.MinQuantity;  // Ví dụ: 1
    int availableQuantity = 0;
    
    // Kiểm tra số lượng trực tiếp từ order
    if (productQuantities.TryGetValue(key, out var directQuantity))
    {
        availableQuantity += directQuantity;
    }
}
```

**Ví dụ:**
- Combo cần: A x1
- Đơn hàng có: A x2
- → `availableQuantity = 2` >= `requiredQuantity = 1` ✅ **ĐỦ**

#### 3.2. Nếu Chưa Đủ → Kiểm Tra Nhóm Thuốc Thay Thế

```csharp
if (availableQuantity < requiredQuantity)
{
    // Tìm nhóm substitution có chứa combo product
    foreach (var group in substitutionGroups)  // group.Key = group_id (bigint)
    {
        var items = group.ToList();  // Tất cả thuốc trong nhóm này
        
        // Kiểm tra xem combo product có trong nhóm này không
        var comboProductInGroup = items.FirstOrDefault(item =>
            item.ProductId == comboProduct.ProductId
            && item.VariationId == comboProduct.VariationId);
        
        if (comboProductInGroup == null) continue;  // Không có trong nhóm này
        
        // Nếu có trong nhóm, kiểm tra xem order có thuốc nào trong nhóm không
        foreach (var groupItem in items)
        {
            // Bỏ qua chính combo product (đã check ở trên)
            if (groupItem.ProductId == comboProduct.ProductId) continue;
            
            // Kiểm tra số lượng groupItem trong order
            int orderItemQuantity = productQuantities[...];
            
            // Nếu có đủ → tính vào availableQuantity
            if (orderItemQuantity >= neededFromGroupItem)
            {
                availableQuantity += equivalentQuantity;
                break;  // Chỉ cần một thuốc trong nhóm match là đủ
            }
        }
    }
}
```

**Ví dụ:**
- Combo cần: A x1
- Đơn hàng có: B x1 (không có A)
- Nhóm thay thế: [A x1, B x1, C x1] (cùng `group_id`)
- → Kiểm tra: B có trong nhóm không? ✅ Có
- → Kiểm tra: Đơn hàng có B không? ✅ Có (B x1)
- → Tính tương đương: B x1 = A x1 (vì cùng quantity = 1)
- → `availableQuantity = 1` >= `requiredQuantity = 1` ✅ **ĐỦ**

### Bước 4: Kết Luận

```csharp
if (availableQuantity >= requiredQuantity)
{
    satisfiesCombo = true;  // Đơn hàng thỏa mãn combo này
    return true;  // Đơn hàng thuộc liệu trình
}
```

## Ví Dụ Cụ Thể

### Ví Dụ 1: Không Cần Thay Thế
- **Combo cần:** A x1, B x1
- **Đơn hàng có:** A x1, B x1
- **Kết quả:** ✅ Match (không cần thay thế)

### Ví Dụ 2: Cần Thay Thế
- **Combo cần:** A x1, B x1
- **Đơn hàng có:** C x1, B x1 (không có A)
- **Nhóm thay thế:** [A x1, C x1] (cùng `group_id = 123456`)
- **Kết quả:** ✅ Match (C thay thế A)

### Ví Dụ 3: Không Match
- **Combo cần:** A x1, B x1
- **Đơn hàng có:** D x1, E x1 (không có A, B)
- **Nhóm thay thế:** [A x1, C x1] (không có D, E)
- **Kết quả:** ❌ Không match

## Lưu Ý Về `group_id` (bigint)

- **Không ảnh hưởng:** `bigint(20)` trong DB = `long` trong C# → So sánh hoạt động bình thường
- **Grouping:** `GroupBy(s => s.GroupId)` hoạt động chính xác với bigint
- **So sánh:** `group.Key == groupId` hoạt động bình thường

## Các Trường Hợp Đặc Biệt

1. **Nhiều nhóm có cùng thuốc:** Chỉ cần một nhóm match là đủ
2. **Nhiều thuốc trong nhóm:** Chỉ cần một thuốc trong nhóm match là đủ
3. **Quantity khác nhau:** Tính tương đương dựa trên `quantity` của từng thuốc trong nhóm

