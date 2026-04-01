-- Kiểm tra orders có created_at ngoài phạm vi 30-31/1/2026
SELECT 
    COUNT(*) as total_orders,
    COUNT(CASE WHEN created_at::date = '2026-01-30' THEN 1 END) as orders_30_01,
    COUNT(CASE WHEN created_at::date = '2026-01-31' THEN 1 END) as orders_31_01,
    COUNT(CASE WHEN created_at::date NOT IN ('2026-01-30', '2026-01-31') THEN 1 END) as orders_outside_range,
    MIN(created_at) as min_created_at,
    MAX(created_at) as max_created_at
FROM orders;

-- Chi tiết orders ngoài phạm vi
SELECT 
    id,
    pancake_order_id,
    created_at,
    status,
    total_amount
FROM orders
WHERE created_at::date NOT IN ('2026-01-30', '2026-01-31')
ORDER BY created_at DESC
LIMIT 50;

