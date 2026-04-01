# Pancake Sync Frontend - Báo Cáo Hiệu Suất

Frontend web application để hiển thị báo cáo hiệu suất nhân viên với các chỉ số:
- **STT**: Số thứ tự
- **Họ Tên**: Tên nhân viên
- **Tổng data nhận**: Tổng số khách hàng được assign
- **Số đơn hoàn**: Số đơn hàng đã hoàn thành
- **Tỉ lệ hoàn đơn**: Tỉ lệ % đơn hoàn / tổng data nhận
- **Tỉ lệ chuyển đổi tháng 1-4**: Tỉ lệ % khách hàng có đơn trong từng tháng
- **Tháng thứ 1**: Liệu trình 2, Liệu trình 3, Số KH chưa upsale
- **Tháng thứ 2**: Liệu trình 2, 3, 4, Số KH chưa upsale
- **Tháng thứ 3**: Liệu trình 2, 3, 4, 5, Số KH chưa upsale
- **Tháng thứ 4**: Liệu trình 2, 3, 4, 5, Liệu trình cuối, Số KH chưa upsale
- **Tháng thứ 5**: Liệu trình 2, 3, 4, 5, Liệu trình cuối, Số KH chưa upsale

## Cài đặt

```bash
cd frontend
npm install
```

## Chạy Development Server

### Option 1: Sử dụng Script Helper (Khuyến nghị)

**Chạy Web API:**
```powershell
.\scripts\run-web-api.ps1
```

**Chạy Frontend:**
```powershell
.\scripts\run-frontend.ps1
```

**Chạy cả 2 cùng lúc:**
```powershell
.\scripts\run-all.ps1
```

### Option 2: Chạy thủ công

**1. Chạy Web API:**
```powershell
cd src\PancakeSync.Web
dotnet run
```
Web API sẽ chạy tại: http://localhost:5163

**2. Chạy Frontend (terminal mới):**
```powershell
cd frontend
npm run dev
```
Frontend sẽ chạy tại: http://localhost:5173
API proxy sẽ forward requests đến: http://localhost:3000 (Web API)

### Lưu ý PowerShell Execution Policy

Nếu gặp lỗi "running scripts is disabled", sử dụng:
```powershell
& 'C:\Program Files\nodejs\npm.cmd' run dev
```
Hoặc chạy script với:
```powershell
.\scripts\run-frontend.ps1
```

## Build Production

```bash
npm run build
```

Output sẽ ở trong thư mục `dist/`

## Cấu trúc

- `src/App.tsx` - Component chính
- `src/components/PerformanceReport.tsx` - Component báo cáo hiệu suất với đầy đủ các cột
- `src/index.css` - Tailwind CSS styles
- `vite.config.ts` - Vite configuration với proxy cho API

## API Integration

Frontend gọi API endpoint:
- `GET /api/reports/performance?fromDate={date}&toDate={date}` - Lấy dữ liệu báo cáo hiệu suất

### Response Format:
```json
{
  "fromDate": "2025-08-01T00:00:00Z",
  "toDate": "2026-01-31T00:00:00Z",
  "data": [
    {
      "stt": 1,
      "userId": "guid",
      "fullName": "Nguyễn Văn A",
      "totalDataReceived": 202,
      "completedOrders": 12,
      "completionRate": 5.9,
      "conversionRateMonth1": 0.0,
      "conversionRateMonth2": 0.0,
      "conversionRateMonth3": 0.0,
      "conversionRateMonth4": 0.0,
      "month1": {
        "month": 1,
        "conversionRate": 0.0,
        "course2": 0,
        "course3": 0,
        "course4": 0,
        "course5": 0,
        "finalCourse": 0,
        "customersNotUpsold": 202
      },
      "month2": { ... },
      "month3": { ... },
      "month4": { ... },
      "month5": { ... }
    }
  ]
}
```

## Environment Variables

Tạo file `.env` trong thư mục `frontend/`:
```
VITE_API_URL=http://localhost:5000
```

Nếu không có, frontend sẽ sử dụng proxy từ `vite.config.ts`.

## Tính năng

- ✅ Hiển thị đầy đủ các cột theo báo cáo
- ✅ Màu sắc phân biệt:
  - Đỏ: Tỉ lệ chuyển đổi (0.0%)
  - Cam/Vàng: Tỉ lệ hoàn đơn cao (>= 8%)
  - Đỏ chữ: Số KH chưa upsale
- ✅ Sticky columns (STT, Họ Tên) khi scroll ngang
- ✅ Responsive với horizontal scroll
- ✅ Loading state và error handling
- ✅ Auto-refresh khi chọn tháng khác
