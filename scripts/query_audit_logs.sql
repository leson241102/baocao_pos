-- =============================================
-- Script SQL để query audit logs từ database
-- MariaDB Schema
-- =============================================

-- 1. Xem tất cả log đăng nhập gần nhất (50 log)
SELECT 
    id,
    user_id,
    user_name,
    action,
    resource,
    ip_address,
    request_method,
    status_code,
    status,
    created_at
FROM audit_logs
WHERE action = 'VIEW_REPORT' OR action LIKE '%LOGIN%' OR action LIKE '%COMBO%'
ORDER BY created_at DESC
LIMIT 50;

-- 2. Thống kê số lần truy cập theo user (nếu có user_id)
SELECT 
    user_id,
    user_name,
    action,
    COUNT(*) as access_count,
    MIN(created_at) as first_access,
    MAX(created_at) as last_access
FROM audit_logs
WHERE user_id IS NOT NULL
GROUP BY user_id, user_name, action
ORDER BY access_count DESC;

-- 3. Xem log theo IP address (để biết ai đang truy cập)
SELECT 
    ip_address,
    COUNT(*) as request_count,
    GROUP_CONCAT(DISTINCT action SEPARATOR ', ') as actions,
    MIN(created_at) as first_request,
    MAX(created_at) as last_request
FROM audit_logs
WHERE ip_address IS NOT NULL
GROUP BY ip_address
ORDER BY request_count DESC
LIMIT 20;

-- 4. Xem log các thao tác quan trọng (save combo, export, etc.)
SELECT 
    id,
    action,
    resource,
    ip_address,
    status,
    status_code,
    error_message,
    created_at
FROM audit_logs
WHERE action IN ('SAVE_COMBO', 'EXPORT_EXCEL', 'VIEW_COMBO')
ORDER BY created_at DESC
LIMIT 100;

-- 5. Xem log lỗi (status = ERROR hoặc FAILED)
SELECT 
    id,
    action,
    resource,
    ip_address,
    status_code,
    error_message,
    details,
    created_at
FROM audit_logs
WHERE status IN ('ERROR', 'FAILED')
ORDER BY created_at DESC
LIMIT 50;

-- 6. Thống kê theo ngày
SELECT 
    DATE(created_at) as log_date,
    action,
    COUNT(*) as count,
    COUNT(DISTINCT ip_address) as unique_ips
FROM audit_logs
WHERE created_at >= DATE_SUB(NOW(), INTERVAL 30 DAY)
GROUP BY DATE(created_at), action
ORDER BY log_date DESC, count DESC;

-- 7. Xem log trong khoảng thời gian cụ thể
SELECT 
    id,
    user_id,
    user_name,
    action,
    resource,
    ip_address,
    status,
    created_at
FROM audit_logs
WHERE created_at >= '2026-03-01 00:00:00'
  AND created_at < '2026-04-01 00:00:00'
ORDER BY created_at DESC;

-- 8. Top 10 IP truy cập nhiều nhất
SELECT 
    ip_address,
    COUNT(*) as total_requests,
    COUNT(DISTINCT action) as unique_actions,
    MAX(created_at) as last_access
FROM audit_logs
WHERE ip_address IS NOT NULL
GROUP BY ip_address
ORDER BY total_requests DESC
LIMIT 10;

