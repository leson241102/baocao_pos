# Cấu trúc Code - Pancake Sync

## 📁 Cấu trúc Thư mục

```
SYNC POS.PANCAKE - DATABASE/
├── src/
│   ├── PancakeSync.Core/          # Core domain models và entities
│   │   ├── Configuration/         # Cấu hình (PancakeConfig, DatabaseConfig, SyncConfig)
│   │   ├── Converters/            # JSON converters (FlexibleStringConverter)
│   │   ├── Entities/              # EF Core entities (Schema mới - Simple)
│   │   │   ├── User.cs
│   │   │   ├── CustomerSimple.cs
│   │   │   ├── Channel.cs
│   │   │   ├── Page.cs
│   │   │   ├── ProductSimple.cs
│   │   │   ├── OrderSimple.cs
│   │   │   ├── OrderItemSimple.cs
│   │   │   ├── Payment.cs
│   │   │   ├── ShippingSimple.cs
│   │   │   ├── OrderStatusHistorySimple.cs
│   │   │   ├── Conversation.cs
│   │   │   ├── Message.cs
│   │   │   ├── TagSimple.cs
│   │   │   ├── OrderTagSimple.cs
│   │   │   ├── CustomerTagSimple.cs
│   │   │   └── SyncLog.cs
│   │   ├── Interfaces/            # Service interfaces
│   │   └── Models/                # API response models
│   │       ├── PancakeOrder.cs
│   │       ├── PancakeCustomer.cs
│   │       └── PancakeProduct.cs
│   │
│   ├── PancakeSync.Infrastructure/ # Infrastructure layer
│   │   ├── Api/                   # Pancake API client
│   │   │   └── PancakeApiClient.cs
│   │   └── Data/                  # Database context
│   │       ├── SyncDbContext.cs   # EF Core DbContext (Schema mới)
│   │       └── DbContextFactory.cs
│   │
│   ├── PancakeSync.Service/       # Business logic
│   │   └── SyncService.cs         # Main sync service (Schema mới)
│   │
│   └── PancakeSync.Console/       # Console application
│       ├── Program.cs
│       ├── CreateDatabaseCommand.cs
│       ├── RecreateDatabaseCommand.cs
│       ├── UpdateDatabaseCommand.cs
│       └── FixDatabaseCommand.cs
│
├── scripts/                       # SQL scripts
│   ├── create_database_simple.sql      # ✅ Schema mới (15 bảng)
│   ├── drop_all_tables_simple.sql      # ✅ Xóa tất cả bảng
│   ├── create_database_normalized.sql  # ❌ Schema cũ (36 bảng) - Không dùng
│   └── drop_all_tables.sql             # ❌ Script cũ - Không dùng
│
└── docs/                          # Tài liệu
    ├── CODE_STRUCTURE.md          # File này
    ├── API_DATA_TYPES_REFERENCE.md
    └── SCHEMA_REDESIGN.md
```

## 🗄️ Database Schema (Mới - 15 bảng)

### Core Tables
1. **users** - Nhân viên
2. **customers** - Khách hàng
3. **channels** - Kênh bán (FB, IG, WEB, ZALO)
4. **pages** - Fanpage/Shop
5. **products** - Sản phẩm

### Order Tables
6. **orders** - Đơn hàng (trung tâm)
7. **order_items** - Chi tiết đơn hàng
8. **payments** - Thanh toán
9. **shipping** - Vận chuyển
10. **order_status_history** - Lịch sử trạng thái

### Communication Tables
11. **conversations** - Luồng chat
12. **messages** - Tin nhắn

### Tag Tables
13. **tags** - Nhãn
14. **order_tags** - N-N: Orders và Tags
15. **customer_tags** - N-N: Customers và Tags

### Utility
16. **sync_logs** - Log đồng bộ

## 🔄 Sync Flow

```
SyncOrdersAsync()
  └─> SyncOrdersBatchSimpleAsync()
      ├─> EnsureChannelsExistAsync()      # Sync channels trước
      ├─> SyncPageSimpleAsync()          # Sync pages trước
      ├─> SyncCustomerSimpleAsync()      # Sync customers trước
      ├─> SyncUsersFromOrderAsync()      # Sync users trước
      ├─> SyncProductSimpleAsync()        # Sync products trước
      ├─> MapPancakeOrderToSimple()      # Map và save orders
      ├─> SyncOrderItemsSimpleAsync()    # Sync order items
      ├─> SyncPaymentsSimpleAsync()      # Sync payments
      ├─> SyncShippingSimpleAsync()      # Sync shipping
      ├─> SyncOrderStatusHistorySimpleAsync() # Sync status history
      └─> SyncOrderTagsSimpleAsync()     # Sync tags
```

## 🧹 Code đã được tối ưu

### ✅ Đã xóa/Comment:
- Tất cả methods của schema cũ (SyncOrdersBatchAsync, MapPancakeOrderToEntity, etc.)
- Các DbSet của schema cũ trong SyncDbContext (đã comment)
- Các entity cũ không còn dùng

### ✅ Đang sử dụng:
- Schema mới (Simple) với 15 bảng
- Methods mới: `SyncOrdersBatchSimpleAsync`, `MapPancakeOrderToSimple`, etc.
- Helper methods: `CreateSyncLogAsync`, `UpdateSyncLogAsync`, `GetLastSyncTimeAsync`, `ConvertToUtc`, `ParseJsonObject`, etc.

## 📝 Lưu ý

1. **Script SQL**: Chỉ sử dụng `create_database_simple.sql` và `drop_all_tables_simple.sql`
2. **Entities**: Chỉ sử dụng các entity có suffix "Simple" hoặc không có suffix (User, Channel, Page, Payment, Conversation, Message, SyncLog)
3. **SyncService**: Chỉ sử dụng các method có suffix "Simple" hoặc không có suffix
4. **Database**: Đảm bảo chỉ có 15 bảng (không tính sync_logs)


