-- =============================================
-- Script SQL để query audit logs từ database
-- Schema đã được cập nhật để khớp với database thực tế
-- =============================================

-- 1. XEM LOG VỚI ĐẦY ĐỦ THÔNG TIN
SELECT 
    id,
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'Địa chỉ IP',
    user_agent AS 'Thiết bị/Browser',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    http_method AS 'Method',
    status_code AS 'HTTP Code',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)',
    error_message AS 'Lỗi (nếu có)',
    actor_name AS 'Tên người dùng',
    device_id AS 'ID Thiết bị'
FROM audit_logs
ORDER BY ts DESC
LIMIT 50;

-- 2. XEM LOG THEO IP (BIẾT AI ĐANG TRUY CẬP)
SELECT 
    ip AS 'Địa chỉ IP',
    COUNT(*) AS 'Số lần truy cập',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    GROUP_CONCAT(DISTINCT action SEPARATOR ', ') AS 'Các hành động',
    MIN(ts) AS 'Lần đầu truy cập',
    MAX(ts) AS 'Lần cuối truy cập',
    GROUP_CONCAT(DISTINCT SUBSTRING(user_agent, 1, 100) SEPARATOR ' | ') AS 'Thiết bị/Browser'
FROM audit_logs
WHERE ip IS NOT NULL
GROUP BY ip
ORDER BY COUNT(*) DESC
LIMIT 20;

-- 3. XEM LOG THEO THIẾT BỊ/BROWSER
SELECT 
    CASE 
        WHEN user_agent LIKE '%Chrome%' THEN 'Chrome'
        WHEN user_agent LIKE '%Firefox%' THEN 'Firefox'
        WHEN user_agent LIKE '%Safari%' AND user_agent NOT LIKE '%Chrome%' THEN 'Safari'
        WHEN user_agent LIKE '%Edge%' THEN 'Edge'
        WHEN user_agent LIKE '%Opera%' THEN 'Opera'
        ELSE 'Khác'
    END AS 'Browser',
    CASE
        WHEN user_agent LIKE '%Windows%' THEN 'Windows'
        WHEN user_agent LIKE '%Mac%' THEN 'macOS'
        WHEN user_agent LIKE '%Linux%' THEN 'Linux'
        WHEN user_agent LIKE '%Android%' THEN 'Android'
        WHEN user_agent LIKE '%iPhone%' OR user_agent LIKE '%iPad%' THEN 'iOS'
        ELSE 'Khác'
    END AS 'Hệ điều hành',
    CASE
        WHEN user_agent LIKE '%Mobile%' OR user_agent LIKE '%Android%' OR user_agent LIKE '%iPhone%' THEN 'Mobile'
        WHEN user_agent LIKE '%Tablet%' OR user_agent LIKE '%iPad%' THEN 'Tablet'
        ELSE 'Desktop'
    END AS 'Loại thiết bị',
    COUNT(*) AS 'Số lần truy cập',
    COUNT(DISTINCT ip) AS 'Số IP khác nhau'
FROM audit_logs
WHERE user_agent IS NOT NULL
GROUP BY Browser, 'Hệ điều hành', 'Loại thiết bị'
ORDER BY COUNT(*) DESC;

-- 4. XEM LOG THEO NGÀY/GIỜ
SELECT 
    DATE(ts) AS 'Ngày',
    HOUR(ts) AS 'Giờ',
    COUNT(*) AS 'Số request',
    COUNT(DISTINCT ip) AS 'Số IP khác nhau',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    AVG(duration_ms) AS 'Thời gian TB (ms)'
FROM audit_logs
WHERE ts >= DATE_SUB(NOW(), INTERVAL 7 DAY)
GROUP BY DATE(ts), HOUR(ts)
ORDER BY DATE(ts) DESC, HOUR(ts) DESC;

-- 5. XEM LOG THEO HÀNH ĐỘNG
SELECT 
    action AS 'Hành động',
    COUNT(*) AS 'Số lần',
    COUNT(DISTINCT ip) AS 'Số IP khác nhau',
    COUNT(DISTINCT DATE(ts)) AS 'Số ngày có hoạt động',
    AVG(duration_ms) AS 'Thời gian TB (ms)',
    MIN(ts) AS 'Lần đầu',
    MAX(ts) AS 'Lần cuối'
FROM audit_logs
GROUP BY action
ORDER BY COUNT(*) DESC;

-- 6. XEM LOG LỖI (FAILED/ERROR)
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'IP',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status_code AS 'HTTP Code',
    status AS 'Trạng thái',
    error_message AS 'Lỗi',
    duration_ms AS 'Thời gian (ms)'
FROM audit_logs
WHERE status IN ('FAILED', 'ERROR')
ORDER BY ts DESC
LIMIT 50;

-- 7. XEM LOG TRONG KHOẢNG THỜI GIAN CỤ THỂ
SELECT 
    DATE_FORMAT(ts, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip AS 'IP',
    user_agent AS 'Thiết bị',
    action AS 'Hành động',
    path AS 'Đường dẫn',
    status AS 'Trạng thái',
    duration_ms AS 'Thời gian (ms)'
FROM audit_logs
WHERE ts >= '2026-03-01 00:00:00'
  AND ts < '2026-04-01 00:00:00'
ORDER BY ts DESC;

-- 8. TOP 10 IP TRUY CẬP NHIỀU NHẤT
SELECT 
    ip AS 'Địa chỉ IP',
    COUNT(*) AS 'Tổng số request',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    COUNT(DISTINCT DATE(ts)) AS 'Số ngày hoạt động',
    AVG(duration_ms) AS 'Thời gian TB (ms)',
    MIN(ts) AS 'Lần đầu',
    MAX(ts) AS 'Lần cuối',
    GROUP_CONCAT(DISTINCT SUBSTRING(user_agent, 1, 80) SEPARATOR ' | ') AS 'Thiết bị'
FROM audit_logs
WHERE ip IS NOT NULL
GROUP BY ip
ORDER BY COUNT(*) DESC
LIMIT 10;

-- 9. XEM LOG THEO USER (NẾU CÓ actor_user_id)
SELECT 
    actor_user_id AS 'User ID',
    actor_name AS 'Tên người dùng',
    COUNT(*) AS 'Số lần truy cập',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    COUNT(DISTINCT ip) AS 'Số IP khác nhau',
    MIN(ts) AS 'Lần đầu',
    MAX(ts) AS 'Lần cuối'
FROM audit_logs
WHERE actor_user_id IS NOT NULL
GROUP BY actor_user_id, actor_name
ORDER BY COUNT(*) DESC;

-- 10. THỐNG KÊ THEO NGÀY (7 NGÀY GẦN NHẤT)
SELECT 
    DATE(ts) AS 'Ngày',
    COUNT(*) AS 'Tổng request',
    COUNT(DISTINCT ip) AS 'Số IP',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    SUM(CASE WHEN status = 'SUCCESS' THEN 1 ELSE 0 END) AS 'Thành công',
    SUM(CASE WHEN status IN ('FAILED', 'ERROR') THEN 1 ELSE 0 END) AS 'Lỗi',
    AVG(duration_ms) AS 'Thời gian TB (ms)'
FROM audit_logs
WHERE ts >= DATE_SUB(NOW(), INTERVAL 7 DAY)
GROUP BY DATE(ts)
ORDER BY DATE(ts) DESC;

