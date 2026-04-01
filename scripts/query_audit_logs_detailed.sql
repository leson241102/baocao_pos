-- =============================================
-- Script SQL chi tiết để query audit logs
-- MariaDB Schema
-- =============================================

-- 1. XEM LOG VỚI ĐẦY ĐỦ THÔNG TIN
SELECT 
    id,
    DATE_FORMAT(created_at, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip_address AS 'Địa chỉ IP',
    user_agent AS 'Thiết bị/Browser',
    action AS 'Hành động',
    resource AS 'Endpoint/Trang',
    request_method AS 'Method',
    status_code AS 'HTTP Code',
    status AS 'Trạng thái',
    error_message AS 'Lỗi (nếu có)',
    details AS 'Chi tiết'
FROM audit_logs
ORDER BY created_at DESC
LIMIT 50;

-- 2. XEM LOG THEO IP (BIẾT AI ĐANG TRUY CẬP)
SELECT 
    ip_address AS 'Địa chỉ IP',
    COUNT(*) AS 'Số lần truy cập',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    GROUP_CONCAT(DISTINCT action SEPARATOR ', ') AS 'Các hành động',
    MIN(created_at) AS 'Lần đầu truy cập',
    MAX(created_at) AS 'Lần cuối truy cập',
    GROUP_CONCAT(DISTINCT SUBSTRING(user_agent, 1, 100) SEPARATOR ' | ') AS 'Thiết bị/Browser'
FROM audit_logs
WHERE ip_address IS NOT NULL
GROUP BY ip_address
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
    COUNT(DISTINCT ip_address) AS 'Số IP khác nhau'
FROM audit_logs
WHERE user_agent IS NOT NULL
GROUP BY Browser, 'Hệ điều hành', 'Loại thiết bị'
ORDER BY COUNT(*) DESC;

-- 4. XEM LOG THEO NGÀY/GIỜ
SELECT 
    DATE(created_at) AS 'Ngày',
    HOUR(created_at) AS 'Giờ',
    COUNT(*) AS 'Số request',
    COUNT(DISTINCT ip_address) AS 'Số IP khác nhau',
    COUNT(DISTINCT action) AS 'Số loại hành động'
FROM audit_logs
WHERE created_at >= DATE_SUB(NOW(), INTERVAL 7 DAY)
GROUP BY DATE(created_at), HOUR(created_at)
ORDER BY DATE(created_at) DESC, HOUR(created_at) DESC;

-- 5. XEM LOG THEO HÀNH ĐỘNG
SELECT 
    action AS 'Hành động',
    COUNT(*) AS 'Số lần',
    COUNT(DISTINCT ip_address) AS 'Số IP khác nhau',
    COUNT(DISTINCT DATE(created_at)) AS 'Số ngày có hoạt động',
    MIN(created_at) AS 'Lần đầu',
    MAX(created_at) AS 'Lần cuối'
FROM audit_logs
GROUP BY action
ORDER BY COUNT(*) DESC;

-- 6. XEM LOG LỖI (FAILED/ERROR)
SELECT 
    DATE_FORMAT(created_at, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip_address AS 'IP',
    action AS 'Hành động',
    resource AS 'Endpoint',
    status_code AS 'HTTP Code',
    status AS 'Trạng thái',
    error_message AS 'Lỗi',
    details AS 'Chi tiết'
FROM audit_logs
WHERE status IN ('FAILED', 'ERROR')
ORDER BY created_at DESC
LIMIT 50;

-- 7. XEM LOG TRONG KHOẢNG THỜI GIAN CỤ THỂ
SELECT 
    DATE_FORMAT(created_at, '%Y-%m-%d %H:%i:%s') AS 'Thời gian',
    ip_address AS 'IP',
    user_agent AS 'Thiết bị',
    action AS 'Hành động',
    resource AS 'Endpoint',
    status AS 'Trạng thái'
FROM audit_logs
WHERE created_at >= '2026-03-01 00:00:00'
  AND created_at < '2026-04-01 00:00:00'
ORDER BY created_at DESC;

-- 8. TOP 10 IP TRUY CẬP NHIỀU NHẤT
SELECT 
    ip_address AS 'Địa chỉ IP',
    COUNT(*) AS 'Tổng số request',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    COUNT(DISTINCT DATE(created_at)) AS 'Số ngày hoạt động',
    MIN(created_at) AS 'Lần đầu',
    MAX(created_at) AS 'Lần cuối',
    GROUP_CONCAT(DISTINCT SUBSTRING(user_agent, 1, 80) SEPARATOR ' | ') AS 'Thiết bị'
FROM audit_logs
WHERE ip_address IS NOT NULL
GROUP BY ip_address
ORDER BY COUNT(*) DESC
LIMIT 10;

-- 9. XEM LOG THEO USER (NẾU CÓ user_id)
SELECT 
    user_id AS 'User ID',
    user_name AS 'Tên người dùng',
    COUNT(*) AS 'Số lần truy cập',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    COUNT(DISTINCT ip_address) AS 'Số IP khác nhau',
    MIN(created_at) AS 'Lần đầu',
    MAX(created_at) AS 'Lần cuối'
FROM audit_logs
WHERE user_id IS NOT NULL
GROUP BY user_id, user_name
ORDER BY COUNT(*) DESC;

-- 10. THỐNG KÊ THEO NGÀY (7 NGÀY GẦN NHẤT)
SELECT 
    DATE(created_at) AS 'Ngày',
    COUNT(*) AS 'Tổng request',
    COUNT(DISTINCT ip_address) AS 'Số IP',
    COUNT(DISTINCT action) AS 'Số loại hành động',
    SUM(CASE WHEN status = 'SUCCESS' THEN 1 ELSE 0 END) AS 'Thành công',
    SUM(CASE WHEN status IN ('FAILED', 'ERROR') THEN 1 ELSE 0 END) AS 'Lỗi'
FROM audit_logs
WHERE created_at >= DATE_SUB(NOW(), INTERVAL 7 DAY)
GROUP BY DATE(created_at)
ORDER BY DATE(created_at) DESC;

