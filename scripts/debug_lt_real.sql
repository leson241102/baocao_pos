-- Script để debug LT_Real calculation
-- Kiểm tra số lượng customers và orders

-- 1. Tổng số customers
SELECT COUNT(*) as total_customers FROM customers;

-- 2. Số customers có orders
SELECT COUNT(DISTINCT customer_id) as customers_with_orders 
FROM orders;

-- 3. Số customers có orders với status = 3 (Đã nhận)
SELECT COUNT(DISTINCT customer_id) as customers_with_received_orders 
FROM orders 
WHERE status = 3;

-- 4. Số lượng orders theo status
SELECT 
    status,
    COUNT(*) as order_count,
    COUNT(DISTINCT customer_id) as customer_count
FROM orders
GROUP BY status
ORDER BY status;

-- 5. Kiểm tra combo trong database
SELECT 
    combo_name,
    COUNT(*) as product_count,
    SUM(quantity) as total_quantity
FROM combo
GROUP BY combo_name;

-- 6. Kiểm tra một số orders có order_items
SELECT 
    o.id,
    o.customer_id,
    o.status,
    o.order_code,
    COUNT(oi.id) as item_count
FROM orders o
LEFT JOIN order_items oi ON oi.order_id = o.id
WHERE o.status = 3
GROUP BY o.id, o.customer_id, o.status, o.order_code
LIMIT 20;

-- 7. Kiểm tra customers có orders nhưng chưa có lt_real
SELECT 
    c.id,
    c.name,
    c.lt_real,
    COUNT(DISTINCT o.id) as total_orders,
    SUM(CASE WHEN o.status = 3 THEN 1 ELSE 0 END) as received_orders
FROM customers c
INNER JOIN orders o ON o.customer_id = c.id
WHERE c.lt_real IS NULL OR c.lt_real = 0
GROUP BY c.id, c.name, c.lt_real
HAVING SUM(CASE WHEN o.status = 3 THEN 1 ELSE 0 END) > 0
LIMIT 20;

