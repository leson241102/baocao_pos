# Schema Redesign - Tóm tắt

## ✅ Đã hoàn thành

### 1. SQL Scripts
- ✅ `scripts/create_database_simple.sql` - Script tạo database mới
- ✅ `scripts/drop_all_tables_simple.sql` - Script xóa tất cả bảng cũ

### 2. Entities mới
- ✅ `User.cs` - Nhân viên
- ✅ `Channel.cs` - Kênh bán
- ✅ `Page.cs` - Fanpage/Shop (đã cập nhật)
- ✅ `CustomerSimple.cs` - Khách hàng
- ✅ `ProductSimple.cs` - Sản phẩm
- ✅ `OrderSimple.cs` - Đơn hàng
- ✅ `OrderItemSimple.cs` - Chi tiết đơn hàng
- ✅ `Payment.cs` - Thanh toán
- ✅ `ShippingSimple.cs` - Vận chuyển
- ✅ `OrderStatusHistorySimple.cs` - Lịch sử trạng thái
- ✅ `Conversation.cs` - Luồng chat
- ✅ `Message.cs` - Tin nhắn
- ✅ `TagSimple.cs` - Nhãn
- ✅ `OrderTagSimple.cs` - N-N Orders và Tags
- ✅ `CustomerTagSimple.cs` - N-N Customers và Tags

### 3. RecreateDatabaseCommand
- ✅ Đã cập nhật để sử dụng script mới (`create_database_simple.sql` và `drop_all_tables_simple.sql`)

## ⏳ Cần làm tiếp

### 1. SyncDbContext
- [ ] Cập nhật `SyncDbContext` để sử dụng các Entity mới
- [ ] Thêm các DbSet mới
- [ ] Cấu hình relationships và indexes

### 2. SyncService
- [ ] Tạo SyncService mới hoặc cập nhật để map dữ liệu từ Pancake API vào schema mới
- [ ] Map Orders → OrderSimple
- [ ] Map OrderItems → OrderItemSimple
- [ ] Map Customers → CustomerSimple
- [ ] Map Products → ProductSimple
- [ ] Map Payments từ order data
- [ ] Map Shipping từ order data
- [ ] Map OrderStatusHistory từ order data
- [ ] Map Tags và OrderTags/CustomerTags

### 3. Testing
- [ ] Test recreate database với schema mới
- [ ] Test sync dữ liệu từ Pancake API
- [ ] Verify dữ liệu được lưu đúng

## 📋 Schema mới

### Bảng chính
1. **users** - Nhân viên (UUID)
2. **customers** - Khách hàng (UUID)
3. **channels** - Kênh bán (INT)
4. **pages** - Fanpage/Shop (UUID)
5. **products** - Sản phẩm (UUID)
6. **orders** - Đơn hàng (UUID) - TRUNG TÂM
7. **order_items** - Chi tiết đơn hàng (UUID)
8. **payments** - Thanh toán (UUID)
9. **shipping** - Vận chuyển (UUID)
10. **order_status_history** - Lịch sử trạng thái (UUID)
11. **conversations** - Luồng chat (UUID)
12. **messages** - Tin nhắn (UUID)
13. **tags** - Nhãn (UUID)
14. **order_tags** - N-N Orders và Tags
15. **customer_tags** - N-N Customers và Tags

### Relationships
- Users 1─n Orders
- Customers 1─n Orders
- Pages 1─n Orders
- Channels 1─n Orders
- Orders 1─n OrderItems
- Products 1─n OrderItems
- Orders 1─n Payments
- Orders 1─1 Shipping
- Orders 1─n OrderStatusHistory
- Customers 1─n Conversations
- Conversations 1─n Messages
- Orders n─n Tags (qua order_tags)
- Customers n─n Tags (qua customer_tags)

## 🚀 Cách sử dụng

1. **Xóa và tạo lại database:**
   ```bash
   dotnet run --project "src/PancakeSync.Console/PancakeSync.Console.csproj" -- --recreate-db
   ```

2. **Sync dữ liệu:**
   ```bash
   dotnet run --project "src/PancakeSync.Console/PancakeSync.Console.csproj" -- --sync-days 7
   ```

## ⚠️ Lưu ý

- Schema mới sử dụng UUID thay vì BIGSERIAL cho các bảng chính
- Schema đơn giản hơn, tập trung vào các bảng chính
- Các nested objects đã được flatten vào các bảng chính hoặc tách thành bảng riêng (payments, shipping, order_status_history)
- Cần cập nhật SyncService để map dữ liệu từ Pancake API vào schema mới

