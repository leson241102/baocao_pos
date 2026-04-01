-- Kiểm tra đơn hàng 252814 có sản phẩm không

-- 1. Kiểm tra thông tin đơn hàng
SELECT 
    id,
    order_code,
    customer_id,
    creator_id,
    status,
    status_name,
    total_price,
    inserted_at
FROM orders
WHERE id = 252814;

-- 2. Kiểm tra các sản phẩm trong đơn hàng
SELECT 
    oi.id AS order_item_id,
    oi.order_id,
    oi.product_id,
    oi.variation_id,
    oi.variation_name,
    oi.quantity,
    oi.price,
    p.name AS product_name,
    p.is_composite
FROM order_items oi
LEFT JOIN products p ON oi.product_id = p.id
WHERE oi.order_id = 252814;

-- 3. Đếm số lượng sản phẩm
SELECT 
    COUNT(*) AS total_items,
    SUM(oi.quantity) AS total_quantity
FROM order_items oi
WHERE oi.order_id = 252814;

-- 4. Kiểm tra customer_id có giá trị không
SELECT 
    o.id,
    o.order_code,
    o.customer_id,
    c.id AS customer_table_id,
    c.name AS customer_name
FROM orders o
LEFT JOIN customers c ON o.customer_id = c.id
WHERE o.id = 252814;

