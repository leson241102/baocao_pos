-- =============================================
-- Script HOÀN CHỈNH - Chạy một lần duy nhất
-- Người tạo đơn: son
-- Khách hàng: Tên A, SĐT: 0888241102
-- 6 đơn hàng từ 2/1/2024 đến 2/6/2024
-- 
-- HƯỚNG DẪN: Chọn toàn bộ script (Ctrl+A) rồi chạy (Ctrl+Enter)
-- =============================================

-- =============================================
-- BƯỚC 0: Sửa cấu trúc bảng order_items (nếu cần)
-- =============================================
-- Thêm AUTO_INCREMENT cho cột id nếu chưa có
ALTER TABLE order_items 
MODIFY COLUMN id BIGINT(20) UNSIGNED NOT NULL AUTO_INCREMENT;

-- =============================================
-- BƯỚC 1: Xóa dữ liệu test cũ (nếu có)
-- =============================================
DELETE FROM order_items WHERE order_id BETWEEN 99990001 AND 99990006;
DELETE FROM orders WHERE id BETWEEN 99990001 AND 99990006;

-- =============================================
-- BƯỚC 2: Tạo user "son" (nếu chưa có)
-- =============================================
INSERT INTO pos_users (id, name, created_at, updated_at)
SELECT 
    CONCAT('user-son-', UNIX_TIMESTAMP()),
    'son',
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM pos_users WHERE name = 'son');

-- =============================================
-- BƯỚC 3: Tạo customer "A" với SĐT "0888241102" (nếu chưa có)
-- =============================================
INSERT INTO customers (id, shop_id, name, inserted_at, updated_at)
SELECT 
    CONCAT('customer-test-', UNIX_TIMESTAMP()),
    1,
    'A',
    NOW(),
    NOW()
WHERE NOT EXISTS (
    SELECT 1 FROM customers c
    INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
    WHERE cpn.phone_number = '0888241102'
);

-- Tạo phone number (nếu chưa có)
INSERT INTO customer_phone_numbers (customer_id, phone_number, is_primary, created_at)
SELECT 
    c.id,
    '0888241102',
    1,
    NOW()
FROM customers c
WHERE c.name = 'A' AND c.shop_id = 1
  AND NOT EXISTS (
    SELECT 1 FROM customer_phone_numbers cpn 
    WHERE cpn.customer_id = c.id AND cpn.phone_number = '0888241102'
  )
LIMIT 1;

-- =============================================
-- BƯỚC 4: Tạo các sản phẩm và variations
-- =============================================

-- TESTOFE PRO
INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-testofe-', UNIX_TIMESTAMP()),
    1,
    'TESTOFE PRO',
    0,
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM products WHERE name LIKE '%TESTOFE PRO%');

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-testofe-', UNIX_TIMESTAMP()),
    p.id,
    1,
    'TESTOFE PRO',
    100000,
    0,
    NOW(),
    NOW()
FROM products p
WHERE p.name LIKE '%TESTOFE PRO%'
  AND NOT EXISTS (SELECT 1 FROM product_variations WHERE product_id = p.id)
LIMIT 1;

-- BETA ZINC MAX
INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-betazinc-', UNIX_TIMESTAMP()),
    1,
    'BETA ZINC MAX',
    0,
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM products WHERE name LIKE '%BETA ZINC MAX%');

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-betazinc-', UNIX_TIMESTAMP()),
    p.id,
    1,
    'BETA ZINC MAX',
    150000,
    0,
    NOW(),
    NOW()
FROM products p
WHERE p.name LIKE '%BETA ZINC MAX%'
  AND NOT EXISTS (SELECT 1 FROM product_variations WHERE product_id = p.id)
LIMIT 1;

-- Duraject 60
INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-duraject-', UNIX_TIMESTAMP()),
    1,
    'Duraject 60',
    0,
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM products WHERE name LIKE '%Duraject 60%');

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-duraject-', UNIX_TIMESTAMP()),
    p.id,
    1,
    'Duraject 60',
    200000,
    0,
    NOW(),
    NOW()
FROM products p
WHERE p.name LIKE '%Duraject 60%'
  AND NOT EXISTS (SELECT 1 FROM product_variations WHERE product_id = p.id)
LIMIT 1;

-- FLUOTIN 20
INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-fluotin-', UNIX_TIMESTAMP()),
    1,
    'FLUOTIN 20 (H/100v)-VN',
    0,
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM products WHERE name LIKE '%FLUOTIN 20%');

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-fluotin-', UNIX_TIMESTAMP()),
    p.id,
    1,
    'FLUOTIN 20 (H/100v)-VN',
    180000,
    0,
    NOW(),
    NOW()
FROM products p
WHERE p.name LIKE '%FLUOTIN 20%'
  AND NOT EXISTS (SELECT 1 FROM product_variations WHERE product_id = p.id)
LIMIT 1;

-- Tadakick 20
INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-tadakick-', UNIX_TIMESTAMP()),
    1,
    'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim',
    0,
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM products WHERE name LIKE '%Tadakick 20%' OR name LIKE '%Tadalafil 20mg%');

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-tadakick-', UNIX_TIMESTAMP()),
    p.id,
    1,
    'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim',
    250000,
    0,
    NOW(),
    NOW()
FROM products p
WHERE (p.name LIKE '%Tadakick 20%' OR p.name LIKE '%Tadalafil 20mg%')
  AND NOT EXISTS (SELECT 1 FROM product_variations WHERE product_id = p.id)
LIMIT 1;

-- =============================================
-- BƯỚC 5: Tạo 6 đơn hàng
-- =============================================

-- Đơn hàng 1: Ngày 2/1/2024 - TESTOFE PRO x2, BETA ZINC MAX x1, Duraject 60 x2
INSERT INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
SELECT 
    99990001,
    1,
    'ORD-TEST-99990001',
    c.id,
    u.id,
    3,
    'Đã nhận',
    750000,
    0,
    750000,
    750000,
    0,
    0,
    'A',
    '0888241102',
    '2024-01-02 10:00:00',
    '2024-01-02 10:00:00',
    0,
    NULL
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
CROSS JOIN pos_users u
WHERE cpn.phone_number = '0888241102'
  AND u.name = 'son'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990001,
    p.id,
    pv.id,
    'TESTOFE PRO',
    2,
    100000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%TESTOFE PRO%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990001,
    p.id,
    pv.id,
    'BETA ZINC MAX',
    1,
    150000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%BETA ZINC MAX%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990001,
    p.id,
    pv.id,
    'Duraject 60',
    2,
    200000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%Duraject 60%'
LIMIT 1;

-- Đơn hàng 2: Ngày 2/2/2024 - TESTOFE PRO x1, BETA ZINC MAX x1, FLUOTIN 20 x3, Tadakick 20 x2
INSERT INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
SELECT 
    99990002,
    1,
    'ORD-TEST-99990002',
    c.id,
    u.id,
    3,
    'Đã nhận',
    1240000,
    0,
    1240000,
    1240000,
    0,
    0,
    'A',
    '0888241102',
    '2024-02-02 10:00:00',
    '2024-02-02 10:00:00',
    0,
    NULL
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
CROSS JOIN pos_users u
WHERE cpn.phone_number = '0888241102'
  AND u.name = 'son'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990002,
    p.id,
    pv.id,
    'TESTOFE PRO',
    1,
    100000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%TESTOFE PRO%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990002,
    p.id,
    pv.id,
    'BETA ZINC MAX',
    1,
    150000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%BETA ZINC MAX%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990002,
    p.id,
    pv.id,
    'FLUOTIN 20 (H/100v)-VN',
    3,
    180000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%FLUOTIN 20%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990002,
    p.id,
    pv.id,
    'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim',
    2,
    250000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE (p.name LIKE '%Tadakick 20%' OR p.name LIKE '%Tadalafil 20mg%')
LIMIT 1;

-- Đơn hàng 3: Ngày 2/3/2024 - TESTOFE PRO x1
INSERT INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
SELECT 
    99990003,
    1,
    'ORD-TEST-99990003',
    c.id,
    u.id,
    3,
    'Đã nhận',
    100000,
    0,
    100000,
    100000,
    0,
    0,
    'A',
    '0888241102',
    '2024-03-02 10:00:00',
    '2024-03-02 10:00:00',
    0,
    NULL
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
CROSS JOIN pos_users u
WHERE cpn.phone_number = '0888241102'
  AND u.name = 'son'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990003,
    p.id,
    pv.id,
    'TESTOFE PRO',
    1,
    100000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%TESTOFE PRO%'
LIMIT 1;

-- Đơn hàng 4: Ngày 2/4/2024 - TESTOFE PRO x1, BETA ZINC MAX x1, FLUOTIN 20 x3, Tadakick 20 x2
INSERT INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
SELECT 
    99990004,
    1,
    'ORD-TEST-99990004',
    c.id,
    u.id,
    3,
    'Đã nhận',
    1240000,
    0,
    1240000,
    1240000,
    0,
    0,
    'A',
    '0888241102',
    '2024-04-02 10:00:00',
    '2024-04-02 10:00:00',
    0,
    NULL
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
CROSS JOIN pos_users u
WHERE cpn.phone_number = '0888241102'
  AND u.name = 'son'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990004,
    p.id,
    pv.id,
    'TESTOFE PRO',
    1,
    100000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%TESTOFE PRO%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990004,
    p.id,
    pv.id,
    'BETA ZINC MAX',
    1,
    150000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%BETA ZINC MAX%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990004,
    p.id,
    pv.id,
    'FLUOTIN 20 (H/100v)-VN',
    3,
    180000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%FLUOTIN 20%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990004,
    p.id,
    pv.id,
    'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim',
    2,
    250000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE (p.name LIKE '%Tadakick 20%' OR p.name LIKE '%Tadalafil 20mg%')
LIMIT 1;

-- Đơn hàng 5: Ngày 2/5/2024 - TESTOFE PRO x2, BETA ZINC MAX x1, Duraject 60 x2
INSERT INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
SELECT 
    99990005,
    1,
    'ORD-TEST-99990005',
    c.id,
    u.id,
    3,
    'Đã nhận',
    750000,
    0,
    750000,
    750000,
    0,
    0,
    'A',
    '0888241102',
    '2024-05-02 10:00:00',
    '2024-05-02 10:00:00',
    0,
    NULL
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
CROSS JOIN pos_users u
WHERE cpn.phone_number = '0888241102'
  AND u.name = 'son'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990005,
    p.id,
    pv.id,
    'TESTOFE PRO',
    2,
    100000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%TESTOFE PRO%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990005,
    p.id,
    pv.id,
    'BETA ZINC MAX',
    1,
    150000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%BETA ZINC MAX%'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990005,
    p.id,
    pv.id,
    'Duraject 60',
    2,
    200000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%Duraject 60%'
LIMIT 1;

-- Đơn hàng 6: Ngày 2/6/2024 - TESTOFE PRO x1
INSERT INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
SELECT 
    99990006,
    1,
    'ORD-TEST-99990006',
    c.id,
    u.id,
    3,
    'Đã nhận',
    100000,
    0,
    100000,
    100000,
    0,
    0,
    'A',
    '0888241102',
    '2024-06-02 10:00:00',
    '2024-06-02 10:00:00',
    0,
    NULL
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
CROSS JOIN pos_users u
WHERE cpn.phone_number = '0888241102'
  AND u.name = 'son'
LIMIT 1;

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
SELECT 
    99990006,
    p.id,
    pv.id,
    'TESTOFE PRO',
    1,
    100000,
    0
FROM products p
INNER JOIN product_variations pv ON p.id = pv.product_id
WHERE p.name LIKE '%TESTOFE PRO%'
LIMIT 1;

-- =============================================
-- KẾT QUẢ
-- =============================================
SELECT '✅ Đã thêm dữ liệu test thành công!' AS Result;
SELECT COUNT(*) AS TotalOrders FROM orders WHERE id BETWEEN 99990001 AND 99990006;
SELECT COUNT(*) AS TotalOrderItems FROM order_items WHERE order_id BETWEEN 99990001 AND 99990006;

