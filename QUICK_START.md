# Quick Start Guide

## 🚀 Bắt đầu nhanh trong 5 phút

### Bước 1: Lấy API Key từ Pancake

1. Đăng nhập Pancake POS
2. Vào **Cài đặt** → **Tích hợp** / **API**
3. Copy **API Key**

### Bước 2: Cấu hình Database

#### PostgreSQL

```bash
# Tạo database
createdb pancake_sync
```

Chỉnh sửa `src/PancakeSync.Console/appsettings.json`:

```json
{
  "Database": {
    "Provider": "PostgreSQL",
    "ConnectionString": "Host=localhost;Port=5432;Database=pancake_sync;Username=postgres;Password=your_password"
  }
}
```

#### SQL Server

```sql
CREATE DATABASE pancake_sync;
```

Chỉnh sửa `appsettings.json`:

```json
{
  "Database": {
    "Provider": "SqlServer",
    "ConnectionString": "Server=localhost;Database=pancake_sync;User Id=sa;Password=your_password;TrustServerCertificate=True;"
  }
}
```

### Bước 3: Cấu hình API Key

Chỉnh sửa `src/PancakeSync.Console/appsettings.json`:

```json
{
  "Pancake": {
    "ApiKey": "YOUR_API_KEY_HERE",
    "ApiKeyHeaderName": "X-API-Key"
  }
}
```

**Lưu ý**: Nếu Pancake API yêu cầu header khác (ví dụ: `api-key`, `X-Api-Key`), đổi `ApiKeyHeaderName` cho phù hợp.

### Bước 4: Build và chạy

```bash
# Build
dotnet build

# Sync lần đầu (kéo 30 ngày gần nhất)
dotnet run --project src/PancakeSync.Console -- --initial

# Sync incremental (chỉ dữ liệu mới/thay đổi)
dotnet run --project src/PancakeSync.Console
```

### Bước 5: Kiểm tra kết quả

```sql
-- Xem số lượng orders đã sync
SELECT COUNT(*) FROM orders;

-- Xem log sync
SELECT * FROM sync_logs ORDER BY started_at DESC LIMIT 5;
```

## ✅ Checklist

- [ ] Đã có API Key từ Pancake
- [ ] Đã tạo database (PostgreSQL hoặc SQL Server)
- [ ] Đã cấu hình ConnectionString
- [ ] Đã cấu hình ApiKey
- [ ] Đã build thành công
- [ ] Đã chạy sync lần đầu

## 🔄 Chạy định kỳ

### Windows (Task Scheduler)

1. Tạo Basic Task
2. Trigger: Mỗi 15 phút
3. Action: Start a program
   - Program: `dotnet`
   - Arguments: `run --project "C:\path\to\src\PancakeSync.Console"`
   - Start in: `C:\path\to\project`

### Linux (Cron)

```bash
# Chỉnh sửa crontab
crontab -e

# Thêm dòng này (chạy mỗi 15 phút)
*/15 * * * * cd /path/to/project && dotnet run --project src/PancakeSync.Console >> /var/log/pancake-sync.log 2>&1
```

## 🐛 Troubleshooting

### Lỗi: "API Key không hợp lệ"
→ Kiểm tra lại ApiKey trong `appsettings.json` và ApiKeyHeaderName có đúng không

### Lỗi: "Database connection failed"
→ Kiểm tra ConnectionString và đảm bảo database đã được tạo

### Không có dữ liệu được sync
→ Kiểm tra logs và bảng `sync_logs` để xem lỗi cụ thể

