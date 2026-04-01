-- =============================================
-- Script SQL để query audit logs theo IP và hành động
-- Xem máy nào đang làm gì vào thời gian nào
-- =============================================

-- 1. XEM LOG THEO IP - BIẾT MÁY NÀO ĐANG LÀM GÌ
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    http_method AS 'Method',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)',
    user_agent AS 'Thiết bị'
FROM audit_logs
WHERE ip IS NOT NULL
ORDER BY ts DESC
LIMIT 50;

-- 2. XEM LOG CỦA MỘT IP CỤ THỂ (ví dụ: 192.168.1.100)
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)'
FROM audit_logs
WHERE ip = '192.168.1.100' -- Thay đổi IP này
ORDER BY ts DESC;

-- 3. XEM CÁC MÁY ĐANG XEM BÁO CÁO
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    duration_ms AS 'Thời gian (ms)',
    user_agent AS 'Thiết bị'
FROM audit_logs
WHERE action = 'XEM_BAO_CAO'
ORDER BY ts DESC
LIMIT 50;

-- 4. XEM CÁC MÁY ĐANG CHỈNH SỬA COMBO
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)',
    error_message AS 'Lỗi (nếu có)'
FROM audit_logs
WHERE action = 'LUU_COMBO'
ORDER BY ts DESC
LIMIT 50;

-- 5. THỐNG KÊ THEO IP - XEM MÁY NÀO TRUY CẬP NHIỀU NHẤT
SELECT 
    ip AS 'Địa chỉ IP',
    COUNT(*) AS 'Số lần truy cập',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    GROUP_CONCAT(DISTINCT action SEPARATOR ', ') AS 'Các hành động',
    MIN(ts) AS 'Lần đầu truy cập',
    MAX(ts) AS 'Lần cuối truy cập',
    GROUP_CONCAT(DISTINCT SUBSTRING(user_agent, 1, 80) SEPARATOR ' | ') AS 'Thiết bị'
FROM audit_logs
WHERE ip IS NOT NULL
GROUP BY ip
ORDER BY COUNT(*) DESC
LIMIT 20;

-- 6. XEM LOG TRONG KHOẢNG THỜI GIAN CỤ THỂ
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái'
FROM audit_logs
WHERE ts >= '2026-03-06 00:00:00'
  AND ts < '2026-03-07 00:00:00'
ORDER BY ts DESC;

-- 7. XEM LOG THEO HÀNH ĐỘNG CỤ THỂ
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)'
FROM audit_logs
WHERE action IN ('XEM_BAO_CAO', 'LUU_COMBO', 'XEM_COMBO', 'XEM_SAN_PHAM')
ORDER BY ts DESC
LIMIT 50;

-- 8. XEM LOG LỖI THEO IP
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái',
    error_message AS 'Lỗi'
FROM audit_logs
WHERE status IN ('FAILED', 'ERROR')
  AND ip IS NOT NULL
ORDER BY ts DESC
LIMIT 50;

-- 9. THỐNG KÊ HOẠT ĐỘNG THEO GIỜ TRONG NGÀY
SELECT 
    HOUR(ts) AS 'Giờ',
    COUNT(*) AS 'Số request',
    COUNT(DISTINCT ip) AS 'Số IP khác nhau',
    GROUP_CONCAT(DISTINCT action SEPARATOR ', ') AS 'Các hành động'
FROM audit_logs
WHERE DATE(ts) = CURDATE()
GROUP BY HOUR(ts)
ORDER BY HOUR(ts) DESC;

-- 10. XEM LOG CỦA MỘT MÁY TRONG NGÀY HÔM NAY
SELECT 
    DATE_FORMAT(ts, '%H:%i:%s') AS 'Thời gian',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)'
FROM audit_logs
WHERE ip = '192.168.1.100' -- Thay đổi IP này
  AND DATE(ts) = CURDATE()
ORDER BY ts DESC;

