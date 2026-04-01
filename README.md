# Pancake POS Sync Service

Hệ thống đồng bộ dữ liệu từ Pancake POS API về database (PostgreSQL / SQL Server).

## 📋 Mục tiêu

Kéo dữ liệu từ POS Pancake về database của bạn:
- **Orders** (Đơn hàng)
- **Customers** (Khách hàng)
- **Products** (Sản phẩm)

## 🚀 Cài đặt

### Yêu cầu

- .NET 8.0 SDK
- PostgreSQL hoặc SQL Server
- **API Key** từ Pancake POS

### Bước 1: Lấy API Key từ Pancake

1. Đăng nhập vào Pancake POS
2. Vào **Cài đặt** → **Tích hợp** / **API** / **Webhook**
3. Copy **API Key**

### Bước 2: Cấu hình

Chỉnh sửa file `src/PancakeSync.Console/appsettings.json`:

```json
{
  "Pancake": {
    "ApiBaseUrl": "https://api.pancake.vn/v1",
    "ApiKey": "YOUR_PANCAKE_API_KEY_HERE",
    "ApiKeyHeaderName": "X-API-Key"
  },
  "Database": {
    "Provider": "PostgreSQL",
    "ConnectionString": "Host=localhost;Port=5432;Database=pancake_sync;Username=postgres;Password=your_password"
  }
}
```

**Lưu ý quan trọng:**
- ✅ **ApiKey** là bắt buộc - không có API Key sẽ không kéo được dữ liệu
- ✅ **ApiKeyHeaderName**: Tên header để gửi API Key (mặc định: `X-API-Key`)
  - Nếu Pancake dùng header khác, đổi thành `api-key`, `X-Api-Key`, hoặc `Bearer` (nếu dùng Authorization header)
- ✅ Điều chỉnh **ConnectionString** theo database của bạn
- ✅ Chọn **Provider**: `PostgreSQL` hoặc `SqlServer`

### Bước 3: Build và chạy

```bash
# Build solution
dotnet build

# Chạy sync lần đầu (kéo dữ liệu 30 ngày gần nhất)
dotnet run --project src/PancakeSync.Console -- --initial

# Chạy sync incremental (chỉ kéo dữ liệu đã thay đổi)
dotnet run --project src/PancakeSync.Console
```

## 📊 Cấu trúc Database

Sau khi chạy lần đầu, các bảng sau sẽ được tạo tự động:

### Bảng `orders`
- `id` (PK)
- `pancake_id` (Unique Index) - ID từ Pancake
- `order_code`
- `total_price`
- `status`
- `customer_id`
- `payment_status`
- `created_at`, `updated_at`, `synced_at`

### Bảng `customers`
- `id` (PK)
- `pancake_id` (Unique Index)
- `name`, `email`, `phone`, `address`
- `created_at`, `updated_at`, `synced_at`

### Bảng `products`
- `id` (PK)
- `pancake_id` (Unique Index)
- `name`, `sku`, `price`, `status`
- `created_at`, `updated_at`, `synced_at`

### Bảng `sync_logs`
- `id` (PK)
- `sync_name` - Tên sync (orders, customers, products)
- `last_sync_time` - Thời gian sync lần cuối
- `status` - Success, Failed, InProgress
- `records_synced` - Số record đã sync
- `error_message`
- `started_at`, `completed_at`, `duration_seconds`

## 🔄 Logic Sync

### Initial Sync (Lần đầu)
- Kéo dữ liệu theo số ngày cấu hình (`InitialSyncDays`, mặc định 30 ngày)
- Loop qua tất cả các trang (pagination)
- Insert tất cả records

### Incremental Sync (Những lần sau)
- Chỉ kéo dữ liệu có `updated_at > last_sync_time`
- Tự động update records đã tồn tại
- Insert records mới

## ⚙️ Cấu hình nâng cao

### appsettings.json

```json
{
  "Pancake": {
    "ApiBaseUrl": "https://api.pancake.vn/v1",
    "ApiKey": "YOUR_API_KEY",
    "ApiKeyHeaderName": "X-API-Key",
    "PageSize": 50,              // Số record mỗi page
    "MaxRetries": 3,              // Số lần retry khi lỗi
    "RetryDelaySeconds": 5        // Delay giữa các lần retry
  },
  "Database": {
    "Provider": "PostgreSQL",     // PostgreSQL hoặc SqlServer
    "ConnectionString": "..."
  },
  "Sync": {
    "SyncOrders": true,           // Có sync orders không
    "SyncCustomers": true,        // Có sync customers không
    "SyncProducts": true,         // Có sync products không
    "InitialSyncDays": 30         // Số ngày kéo về khi sync lần đầu
  }
}
```

## 🔧 Chạy như Cron Job / Scheduled Task

### Windows Task Scheduler

1. Tạo task mới
2. Trigger: Mỗi 15 phút hoặc theo nhu cầu
3. Action: Chạy `dotnet run --project src/PancakeSync.Console`

### Linux Cron

```bash
# Chạy mỗi 15 phút
*/15 * * * * cd /path/to/project && dotnet run --project src/PancakeSync.Console
```

### Docker / Container

Có thể build thành Docker image và chạy định kỳ bằng cron job trong container.

## 🛡️ Error Handling

Hệ thống tự động xử lý:

- ✅ **Token hết hạn**: Báo lỗi rõ ràng
- ✅ **Rate limit**: Tự động retry sau delay
- ✅ **Network error**: Retry với exponential backoff
- ✅ **Duplicate records**: Unique index trên `pancake_id` đảm bảo không trùng

## 📝 Logs

Tất cả logs được ghi vào:
- Console output
- Bảng `sync_logs` trong database

Xem log sync:
```sql
SELECT * FROM sync_logs 
ORDER BY started_at DESC 
LIMIT 10;
```

## 🐛 Troubleshooting

### Lỗi: "API Key không hợp lệ"
- Kiểm tra lại ApiKey trong `appsettings.json`
- Đảm bảo API Key đúng và có quyền truy cập
- Kiểm tra ApiKeyHeaderName có đúng với yêu cầu của Pancake API không

### Lỗi: "Database connection failed"
- Kiểm tra ConnectionString
- Đảm bảo database đã được tạo
- Kiểm tra firewall/network

### Không sync được dữ liệu
- Kiểm tra API endpoint có đúng không
- Xem logs để biết lỗi cụ thể
- Kiểm tra `sync_logs` table để xem status

## 📦 Cấu trúc Project

```
PancakeSync/
├── src/
│   ├── PancakeSync.Core/          # Models, Entities, Interfaces
│   ├── PancakeSync.Infrastructure/ # API Client, Database
│   ├── PancakeSync.Service/        # Sync Logic
│   └── PancakeSync.Console/        # Console Application
└── README.md
```

## 🔐 Bảo mật

- ⚠️ **KHÔNG commit** file `appsettings.json` có chứa ApiKey vào Git
- Sử dụng `appsettings.Development.json` cho local development
- Sử dụng Environment Variables hoặc Secret Manager cho production

## 📞 Support

Nếu gặp vấn đề, kiểm tra:
1. Logs trong console
2. Bảng `sync_logs` trong database
3. API documentation của Pancake

---

**Lưu ý quan trọng**: Đảm bảo bạn có **API Key hợp lệ** từ Pancake trước khi chạy sync!

