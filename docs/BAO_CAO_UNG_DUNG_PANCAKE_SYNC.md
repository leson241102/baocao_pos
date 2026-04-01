# Báo cáo ứng dụng Pancake Sync

Tài liệu dùng để trình bày nội bộ hoặc đối chiếu với POS: **mục đích hệ thống**, **cách lấy dữ liệu**, **cách tính các chỉ số** trên Dashboard và Báo cáo hiệu suất.

---

## 1. Tổng quan và mục đích

**Pancake Sync** là hệ thống đồng bộ và báo cáo trên dữ liệu đơn hàng / khách hàng lưu tại **MariaDB** (dữ liệu nguồn gắn với quy trình bán hàng Pancake/POS).

| Mục đích | Mô tả |
|----------|--------|
| Đồng bộ dữ liệu | Đưa dữ liệu từ nguồn (POS/API) vào CSDL để phân tích tập trung. |
| Báo cáo hiệu suất | Theo dõi doanh thu, số đơn, phân bổ LT (liệu trình) theo nhân viên trong khoảng thời gian chọn. |
| Dashboard thống kê | Tổng hợp nhanh KPI, top nhân viên, biểu đồ tăng trưởng doanh thu; đối chiếu với cách đếm trên POS (COD + trả trước). |
| Vận hành | API ASP.NET Core; giao diện web React (Vite); có thể mở qua mạng nội bộ hoặc tunnel (ngrok). |

---

## 2. Kiến trúc kỹ thuật (rút gọn)

| Thành phần | Công nghệ | Ghi chú |
|------------|-----------|---------|
| API | ASP.NET Core (`PancakeSync.Web`) | REST, ví dụ cổng mặc định phát triển `http://localhost:3000`. |
| Giao diện | React + TypeScript + Vite | Dev thường chạy `http://localhost:6868`; proxy `/api` → backend. |
| CSDL | MariaDB / MySQL | Bảng chính: `orders`, `order_status_histories`, `pos_users`, `customers`, … |
| Cấu hình | Biến môi trường / `appsettings` | Chuỗi kết nối DB, URL API cho frontend (`VITE_API_BASE_URL` / `VITE_API_URL`). |

---

## 3. Nguyên tắc thời gian: lịch Việt Nam (UTC+7) và CSDL (UTC)

- **Giao diện** chọn ngày theo **lịch ngày tại Việt Nam** (ô Từ ngày / Đến ngày, `input type="date"`).
- **Truy vấn CSDL** dùng mốc thời gian **UTC** để khớp cách lưu `inserted_at`, `updated_at` trên server.
- API nhận tham số **`fromDayVn`**, **`toDayVn`** (định dạng `yyyy-MM-dd`):  
  - `toDayVn` là **ngày cuối cùng được tính (inclusive)**.  
  - Backend chuyển sang khoảng UTC nửa đêm VN: **`[00:00 ngày bắt đầu VN, 00:00 ngày sau ngày cuối VN)`** (tương đương điều kiện SQL `>= @start AND < @end`).
- Múi giờ dùng **`Asia/Ho_Chi_Minh`** (hoặc tương đương trên Windows) khi đổi `DateOnly` → UTC.

---

## 4. Định nghĩa doanh thu (khớp POS)

Trên POS, tổng tiền thường hiển thị:

**Tổng doanh thu (tiền thu) ≈ COD + Trả trước**

Trong CSDL ứng dụng:

- **`orders.cod`** — tiền thu khi giao (COD).  
- **`orders.prepaid`** — tổng tiền trả trước.

Công thức dùng trong báo cáo tổng hợp:

```text
Doanh thu đơn = IFNULL(cod, 0) + IFNULL(prepaid, 0)
```

*(Trước đây một số chỗ dùng `total_price_after_sub_discount`; đã thống nhất về COD + prepaid để sát POS.)*

---

## 5. Bộ lọc nghiệp vụ chung (Dashboard KPI, Báo cáo hiệu suất tối ưu)

Các báo cáo “doanh số / hiệu suất” theo khoảng ngày thường áp dụng **cùng một khung logic** sau (khi dùng lịch sử xác nhận, không dùng `inserted_at` làm mốc DATA):

| Thành phần | Điều kiện |
|-------------|-----------|
| Nguồn đơn | Chỉ đơn **Zalo** (`order_sources_name` chứa `Zalo`). |
| Mốc “đã xác nhận” | Trong `order_status_histories`, bản ghi có **`new_status = 1`**, thời điểm **`updated_at`** nằm trong khoảng UTC tương ứng khoảng ngày đã chọn. Với mỗi đơn, trong khoảng đó lấy **một** mốc (thường là bản ghi xác nhận **mới nhất** trong khoảng). |
| Trạng thái đơn hiện tại | **Không** tính đơn hoàn / hủy: **`status NOT IN (6, 7)`** khi đưa vào tập “có trong kỳ”. |
| Doanh thu & số đơn (KPI chính) | Chỉ đơn **`status = 3` (đã nhận)** mới được cộng **doanh thu** và đếm vào **tổng đơn** tương ứng cột KPI. |
| Nhân viên | Chỉ đơn có **`creator_id`** thuộc `pos_users` thỏa điều kiện lọc user (mục 6). |

---

## 6. Lọc nhân viên (`excludeSaleStaff`)

Tham số API: **`excludeSaleStaff`** (mặc định thường là `true` trên Dashboard).

- **`true`**: Loại user có tên chứa **`sale`** hoặc **`ads`** (không phân biệt hoa thường); **không** còn bắt buộc tên phải có chữ số.  
- **`false`**: Mọi user có tên không rỗng (theo điều kiện SQL tương ứng).

Mục đích: giảm nhiễu từ tài khoản marketing/ads khi xem hiệu suất bán hàng; có thể tắt để khớp tổng số đơn với POS nếu POS không lọc tương đương.

---

## 7. API và màn hình chính

### 7.1. `GET /api/reports/performance` (Báo cáo hiệu suất / Dashboard KPI)

- **Mục đích**: Bảng theo **từng nhân viên**: doanh thu, số đơn, LT (theo rule `lt_real` / combo), v.v.  
- **Tham số ngày khuyến nghị**: `fromDayVn`, `toDayVn` (lịch VN).  
- **Query tối ưu**: SQL thô (`GetPerformanceReportOptimized`) với CTE `confirmed_orders` + `user_metrics`, tham số `@start` / `@end` UTC.  
- **Cộng doanh thu**: `SUM` trên `(cod + prepaid)` cho đơn **đã nhận (3)** trong tập đã lọc.

### 7.2. `GET /api/reports/revenue-growth` (Tăng trưởng doanh thu trên Dashboard)

**Không dùng chung** hai ô Từ/Đến ngày của Dashboard; luôn tính từ **“hôm nay” theo lịch VN**.

| Chế độ | Cách lấy dữ liệu |
|--------|------------------|
| **`mode=day`** (7 ngày) | 7 ngày lịch VN lùi từ hôm nay, một cửa sổ UTC. Chỉ Zalo; đếm theo ngày **xác nhận** (`new_status=1` trong ngày đó); **không** bắt buộc `status=3`; loại trừ hoàn/hủy (6,7). Doanh thu: **COD + prepaid**. |
| **`mode=month`** (6 tháng) | 6 tháng lịch VN lùi từ tháng hiện tại. **Mỗi tháng một truy vấn riêng** với `@start`/`@end` = **đúng tháng đó** (VN → UTC), **cùng logic** với báo cáo KPI theo tháng: Zalo, xác nhận trong tháng, **đã nhận (3)**, không 6/7, **COD + prepaid**. |

Nhờ đó cột **tháng** trên biểu đồ 6 tháng **khớp** với tổng doanh thu khi trên Dashboard chọn **cùng đúng tháng đó** (cùng quy tắc).

### 7.3. `GET /api/reports/order-details`

- Đơn chi tiết theo nhân viên / lọc; khi dùng `fromDayVn`/`toDayVn` cùng chuyển UTC như trên.  
- Thường dùng sau khi chọn nhân viên trên Dashboard.

---

## 8. Frontend Dashboard (hành vi người dùng)

- **Tải dữ liệu**: Chọn Từ ngày / Đến ngày, bấm **“Tải Dashboard”** — mới gọi API performance và tăng trưởng doanh thu (không tự tải khi mới vào trang).  
- **KPI**: Tổng doanh thu, tổng đơn = cộng các dòng nhân viên trả về.  
- **Tăng trưởng doanh thu**: Chế độ 7 ngày / 6 tháng đổi sau khi đã tải lần đầu; chỉ gọi lại API `revenue-growth`.

---

## 9. Bảng dữ liệu liên quan (tham chiếu)

| Bảng | Vai trò trong báo cáo |
|------|------------------------|
| `orders` | `cod`, `prepaid`, `status`, `creator_id`, `order_sources_name`, `inserted_at`, `updated_at`, … |
| `order_status_histories` | Mốc đổi trạng thái; `new_status = 1` dùng làm “đã xác nhận” trong khoảng thời gian. |
| `pos_users` | Nhân viên tạo đơn; áp dụng lọc `excludeSaleStaff`. |
| `customers` | `lt_real` và các rule LT nâng cao (xem thêm `docs/CALCULATION_LOGIC.md`). |

---

## 10. Tài liệu liên quan trong repo

| File | Nội dung |
|------|----------|
| `docs/CALCULATION_LOGIC.md` | Chi tiết `lt_real`, `lt_type`, LT1–LT4, v.v. |
| `frontend/README.md` | Hướng dẫn chạy frontend / proxy. |
| `src/PancakeSync.Web/Controllers/ReportsControllerMariaDB.cs` | Logic API báo cáo MariaDB. |

---

## 11. Phiên bản tài liệu

- **Mục đích**: Báo cáo mô tả và đối chiếu nghiệp vụ — không thay cho hợp đồng hoặc SLA kỹ thuật.  
- **Cập nhật**: Nên ghi chú ngày và phiên bản phần mềm khi trình bày chính thức.

---

*Bản nháp tổng hợp theo codebase và quy tắc đã triển khai trong dự án Pancake Sync.*
