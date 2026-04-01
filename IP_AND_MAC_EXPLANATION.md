# Giải thích về IP Address và MAC Address trong Audit Logs

## 📋 IP Address (Địa chỉ IP) - Hiện tại đang lưu

### IP Address là gì?
- **IP Address** là địa chỉ mạng của máy tính trong mạng Internet/LAN
- Ví dụ: `192.168.1.100`, `127.0.0.1`, `::1` (IPv6 localhost)
- Được gán bởi router/DHCP server hoặc cấu hình tĩnh

### Hiện tại trong `audit_logs.ip_address`:
- Đang lưu địa chỉ IP của **client** (máy tính người dùng) gửi request
- Lấy từ HTTP request headers:
  - `X-Forwarded-For` (nếu có proxy/load balancer)
  - `RemoteIpAddress` (IP trực tiếp từ connection)
- **Có thể lấy được** từ HTTP request ✅

### Ví dụ:
```
ip_address = "192.168.1.100"  // IP của máy tính người dùng trong mạng LAN
ip_address = "::1"             // IPv6 localhost (khi test local)
ip_address = "203.0.113.45"   // IP public (khi truy cập từ Internet)
```

---

## 🔒 MAC Address (Địa chỉ MAC) - KHÔNG THỂ LẤY TỪ HTTP REQUEST

### MAC Address là gì?
- **MAC Address** là địa chỉ vật lý của card mạng (Network Interface Card)
- Ví dụ: `00:1B:44:11:3A:B7`, `AA:BB:CC:DD:EE:FF`
- Được gán bởi nhà sản xuất, là duy nhất cho mỗi card mạng
- Không thay đổi (trừ khi dùng MAC spoofing)

### Tại sao KHÔNG THỂ lấy MAC từ HTTP request?
1. **HTTP là giao thức layer 7** (Application Layer)
2. **MAC address chỉ có trong layer 2** (Data Link Layer - Ethernet)
3. Khi request đi qua router/Internet, MAC address bị thay đổi ở mỗi hop
4. HTTP request chỉ chứa:
   - IP address (layer 3)
   - Port number (layer 4)
   - HTTP headers (layer 7)
   - **KHÔNG có MAC address**

### Có thể lấy MAC address từ đâu?

#### ❌ KHÔNG THỂ:
- Từ HTTP request (server-side)
- Từ backend API

#### ✅ CÓ THỂ (nhưng hạn chế):
1. **Client-side JavaScript** (cần quyền đặc biệt):
   ```javascript
   // Chỉ hoạt động trên một số browser/OS cụ thể
   // Yêu cầu HTTPS và quyền đặc biệt
   // Không hoạt động trên web thông thường
   ```

2. **Server-side Network Interface** (chỉ lấy được MAC của server):
   ```csharp
   // Chỉ lấy được MAC address của SERVER
   // KHÔNG lấy được MAC address của CLIENT
   NetworkInterface.GetAllNetworkInterfaces()
   ```

---

## 💡 Giải pháp đề xuất

### Option 1: Giữ nguyên IP Address (Khuyến nghị)
- ✅ Đã hoạt động tốt
- ✅ Có thể xác định máy tính trong mạng LAN (nếu dùng IP tĩnh)
- ✅ Có thể xác định vị trí địa lý (nếu có IP public)

### Option 2: Thêm MAC Address column (Hạn chế)
- ⚠️ Chỉ có thể lấy từ client-side JavaScript (không đáng tin cậy)
- ⚠️ Hoặc lưu MAC của server (không phải client)
- ❌ Không thể lấy MAC của client từ HTTP request

### Option 3: Lưu thêm thông tin khác
- `user_agent`: Đã có - thông tin browser/device
- `details`: Đã có - có thể lưu thêm thông tin device
- Có thể thêm: `device_id`, `browser_fingerprint` (từ client-side)

---

## 🔍 Ví dụ thực tế

### Request từ client:
```
Client IP: 192.168.1.100
Client MAC: 00:1B:44:11:3A:B7 (KHÔNG có trong HTTP request)
```

### HTTP Request Headers:
```
GET /api/reports/performance HTTP/1.1
Host: localhost:3000
User-Agent: Mozilla/5.0...
X-Forwarded-For: 192.168.1.100  ← IP address (CÓ)
RemoteIpAddress: 192.168.1.100   ← IP address (CÓ)
MAC Address: ???                 ← KHÔNG CÓ
```

### Kết quả trong database:
```sql
SELECT ip_address, user_agent FROM audit_logs;

ip_address: "192.168.1.100"  ✅
user_agent: "Mozilla/5.0..."  ✅
mac_address: NULL             ❌ (không thể lấy)
```

---

## 📝 Kết luận

1. **IP Address**: ✅ Đang lưu đúng - là IP của client
2. **MAC Address**: ❌ Không thể lấy từ HTTP request
3. **Giải pháp**: Giữ nguyên IP address, có thể thêm thông tin khác từ `user_agent` hoặc `details`

Nếu bạn muốn xác định máy tính cụ thể, có thể:
- Dùng IP address (nếu dùng IP tĩnh trong LAN)
- Dùng `user_agent` + `ip_address` để tạo fingerprint
- Yêu cầu client gửi thêm thông tin (nếu cần)

