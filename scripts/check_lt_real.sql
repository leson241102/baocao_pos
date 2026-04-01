-- Script để kiểm tra cột lt_real trong database
-- Sử dụng trong DBeaver để kiểm tra

-- 1. Kiểm tra xem cột lt_real đã tồn tại chưa
SELECT 
    COLUMN_NAME,
    DATA_TYPE,
    IS_NULLABLE,
    COLUMN_DEFAULT,
    COLUMN_COMMENT
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = 'customers'
  AND COLUMN_NAME = 'lt_real';

-- 2. Kiểm tra số lượng customers có lt_real
SELECT 
    COUNT(*) as total_customers,
    COUNT(lt_real) as customers_with_lt_real,
    COUNT(*) - COUNT(lt_real) as customers_without_lt_real,
    SUM(CASE WHEN lt_real IS NULL THEN 1 ELSE 0 END) as null_count,
    SUM(CASE WHEN lt_real = 0 THEN 1 ELSE 0 END) as zero_count,
    SUM(CASE WHEN lt_real > 0 THEN 1 ELSE 0 END) as positive_count
FROM customers;

-- 3. Xem một số customers có lt_real
SELECT 
    id,
    name,
    lt_real,
    (SELECT COUNT(*) FROM orders WHERE customer_id = customers.id AND status = 3) as total_orders_received
FROM customers
WHERE lt_real IS NOT NULL
ORDER BY lt_real DESC
LIMIT 20;

-- 4. Kiểm tra customers có orders nhưng chưa có lt_real
SELECT 
    c.id,
    c.name,
    c.lt_real,
    COUNT(o.id) as total_orders,
    SUM(CASE WHEN o.status = 3 THEN 1 ELSE 0 END) as orders_received
FROM customers c
LEFT JOIN orders o ON o.customer_id = c.id
WHERE c.lt_real IS NULL
GROUP BY c.id, c.name, c.lt_real
HAVING COUNT(o.id) > 0
LIMIT 20;

