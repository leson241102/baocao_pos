-- Kiểm tra các đơn hàng có id 26197, 26060, 26015 (mã đơn = orders.id)
-- Xem lt_type, tick, status, creator_id, và ngày xác nhận

SELECT 
    o.id,
    o.creator_id,
    o.status,
    o.lt_type,
    o.tick,
    o.inserted_at,
    osh.updated_at as confirmed_at,
    osh.new_status
FROM orders o
LEFT JOIN order_status_histories osh ON o.id = osh.order_id AND osh.new_status = 1
WHERE o.id IN (26197, 26060, 26015)
ORDER BY o.id;

-- Kiểm tra tất cả orders của nhân viên này trong tháng 6/2024

SELECT 
    o.id,
    o.status,
    o.lt_type,
    o.tick,
    CASE 
        WHEN o.status = 3 AND o.tick = 0 AND o.lt_type = 'ODD' THEN 'LT Lẻ'
        WHEN o.status = 3 AND o.tick = 0 AND o.lt_type = 'HALF' THEN 'LT 1/2'
        WHEN o.status = 3 AND o.tick = 0 AND o.lt_type = 'FULL' THEN 'LT'
        ELSE 'Khác'
    END as category,
    osh.updated_at as confirmed_at
FROM orders o
LEFT JOIN order_status_histories osh ON o.id = osh.order_id AND osh.new_status = 1
WHERE o.creator_id = (
    SELECT id FROM pos_users WHERE name LIKE '%Nguyễn Thị Hiền%' LIMIT 1
)
AND osh.updated_at >= '2024-06-01 00:00:00'
AND osh.updated_at < '2024-07-01 00:00:00'
AND o.order_sources_name LIKE '%Zalo%'
ORDER BY o.id;
