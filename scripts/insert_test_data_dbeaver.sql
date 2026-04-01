-- =============================================
-- Script thêm dữ liệu test cho khách hàng A
-- Người tạo đơn: son
-- Khách hàng: Tên A, SĐT: 0888241102
-- 6 đơn hàng từ 2/1/2024 đến 2/6/2024
-- 
-- HƯỚNG DẪN: Chạy toàn bộ script trong DBeaver (Ctrl+A rồi Ctrl+Enter)
-- =============================================

-- =============================================
-- BƯỚC 1: Tạo hoặc lấy user "son"
-- =============================================
SET @user_son_id = NULL;
SELECT @user_son_id := id FROM pos_users WHERE name = 'son' LIMIT 1;

-- Nếu chưa có, tạo mới
INSERT INTO pos_users (id, name, created_at, updated_at)
SELECT 
    CONCAT('user-son-', UNIX_TIMESTAMP()),
    'son',
    NOW(),
    NOW()
WHERE NOT EXISTS (SELECT 1 FROM pos_users WHERE name = 'son');

-- Lấy lại ID (quan trọng!)
SELECT @user_son_id := id FROM pos_users WHERE name = 'son' LIMIT 1;

-- Kiểm tra user_son_id
SELECT CONCAT('User son ID: ', IFNULL(@user_son_id, 'NULL - LỖI!')) AS CheckUser;

-- =============================================
-- BƯỚC 2: Tạo hoặc lấy customer "A" với SĐT "0888241102"
-- =============================================
SET @customer_id = NULL;

-- Tìm customer theo phone number
SELECT @customer_id := c.id 
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
WHERE cpn.phone_number = '0888241102'
LIMIT 1;

-- Nếu chưa có customer, tạo mới (dùng INSERT ... SELECT với WHERE)
INSERT INTO customers (id, shop_id, name, inserted_at, updated_at)
SELECT 
    CONCAT('customer-test-', UNIX_TIMESTAMP()),
    1,
    'A',
    NOW(),
    NOW()
WHERE @customer_id IS NULL;

-- Lấy lại customer_id sau khi insert
SELECT @customer_id := c.id 
FROM customers c
INNER JOIN customer_phone_numbers cpn ON c.id = cpn.customer_id
WHERE cpn.phone_number = '0888241102'
LIMIT 1;

-- Nếu vẫn chưa có (chưa có phone number), lấy customer mới nhất
SELECT @customer_id := id FROM customers WHERE name = 'A' AND shop_id = 1 ORDER BY inserted_at DESC LIMIT 1;

-- Tạo phone number nếu chưa có
INSERT INTO customer_phone_numbers (customer_id, phone_number, is_primary, created_at)
SELECT 
    @customer_id,
    '0888241102',
    1,
    NOW()
WHERE @customer_id IS NOT NULL 
  AND NOT EXISTS (SELECT 1 FROM customer_phone_numbers WHERE customer_id = @customer_id AND phone_number = '0888241102');

-- Kiểm tra customer_id
SELECT CONCAT('Customer ID: ', IFNULL(@customer_id, 'NULL - LỖI!')) AS CheckCustomer;

-- =============================================
-- BƯỚC 3: Tạo các sản phẩm và variations
-- =============================================

-- TESTOFE PRO
SET @product_testofe_id = NULL;
SELECT @product_testofe_id := id FROM products WHERE name LIKE '%TESTOFE PRO%' LIMIT 1;

INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-testofe-', UNIX_TIMESTAMP()),
    1,
    'TESTOFE PRO',
    0,
    NOW(),
    NOW()
WHERE @product_testofe_id IS NULL;

SELECT @product_testofe_id := id FROM products WHERE name LIKE '%TESTOFE PRO%' ORDER BY created_at DESC LIMIT 1;

SET @variation_testofe_id = NULL;
SELECT @variation_testofe_id := id FROM product_variations WHERE product_id = @product_testofe_id LIMIT 1;

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-testofe-', UNIX_TIMESTAMP()),
    @product_testofe_id,
    1,
    'TESTOFE PRO',
    100000,
    0,
    NOW(),
    NOW()
WHERE @variation_testofe_id IS NULL;

SELECT @variation_testofe_id := id FROM product_variations WHERE product_id = @product_testofe_id ORDER BY created_at DESC LIMIT 1;

-- BETA ZINC MAX
SET @product_betazinc_id = NULL;
SELECT @product_betazinc_id := id FROM products WHERE name LIKE '%BETA ZINC MAX%' LIMIT 1;

INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-betazinc-', UNIX_TIMESTAMP()),
    1,
    'BETA ZINC MAX',
    0,
    NOW(),
    NOW()
WHERE @product_betazinc_id IS NULL;

SELECT @product_betazinc_id := id FROM products WHERE name LIKE '%BETA ZINC MAX%' ORDER BY created_at DESC LIMIT 1;

SET @variation_betazinc_id = NULL;
SELECT @variation_betazinc_id := id FROM product_variations WHERE product_id = @product_betazinc_id LIMIT 1;

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-betazinc-', UNIX_TIMESTAMP()),
    @product_betazinc_id,
    1,
    'BETA ZINC MAX',
    150000,
    0,
    NOW(),
    NOW()
WHERE @variation_betazinc_id IS NULL;

SELECT @variation_betazinc_id := id FROM product_variations WHERE product_id = @product_betazinc_id ORDER BY created_at DESC LIMIT 1;

-- Duraject 60
SET @product_duraject_id = NULL;
SELECT @product_duraject_id := id FROM products WHERE name LIKE '%Duraject 60%' LIMIT 1;

INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-duraject-', UNIX_TIMESTAMP()),
    1,
    'Duraject 60',
    0,
    NOW(),
    NOW()
WHERE @product_duraject_id IS NULL;

SELECT @product_duraject_id := id FROM products WHERE name LIKE '%Duraject 60%' ORDER BY created_at DESC LIMIT 1;

SET @variation_duraject_id = NULL;
SELECT @variation_duraject_id := id FROM product_variations WHERE product_id = @product_duraject_id LIMIT 1;

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-duraject-', UNIX_TIMESTAMP()),
    @product_duraject_id,
    1,
    'Duraject 60',
    200000,
    0,
    NOW(),
    NOW()
WHERE @variation_duraject_id IS NULL;

SELECT @variation_duraject_id := id FROM product_variations WHERE product_id = @product_duraject_id ORDER BY created_at DESC LIMIT 1;

-- FLUOTIN 20 (H/100v)-VN
SET @product_fluotin_id = NULL;
SELECT @product_fluotin_id := id FROM products WHERE name LIKE '%FLUOTIN 20%' LIMIT 1;

INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-fluotin-', UNIX_TIMESTAMP()),
    1,
    'FLUOTIN 20 (H/100v)-VN',
    0,
    NOW(),
    NOW()
WHERE @product_fluotin_id IS NULL;

SELECT @product_fluotin_id := id FROM products WHERE name LIKE '%FLUOTIN 20%' ORDER BY created_at DESC LIMIT 1;

SET @variation_fluotin_id = NULL;
SELECT @variation_fluotin_id := id FROM product_variations WHERE product_id = @product_fluotin_id LIMIT 1;

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-fluotin-', UNIX_TIMESTAMP()),
    @product_fluotin_id,
    1,
    'FLUOTIN 20 (H/100v)-VN',
    180000,
    0,
    NOW(),
    NOW()
WHERE @variation_fluotin_id IS NULL;

SELECT @variation_fluotin_id := id FROM product_variations WHERE product_id = @product_fluotin_id ORDER BY created_at DESC LIMIT 1;

-- Tadakick 20 (Tadalafil 20mg)
SET @product_tadakick_id = NULL;
SELECT @product_tadakick_id := id FROM products WHERE name LIKE '%Tadakick 20%' OR name LIKE '%Tadalafil 20mg%' LIMIT 1;

INSERT INTO products (id, shop_id, name, is_composite, created_at, updated_at)
SELECT 
    CONCAT('product-tadakick-', UNIX_TIMESTAMP()),
    1,
    'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim',
    0,
    NOW(),
    NOW()
WHERE @product_tadakick_id IS NULL;

SELECT @product_tadakick_id := id FROM products WHERE (name LIKE '%Tadakick 20%' OR name LIKE '%Tadalafil 20mg%') ORDER BY created_at DESC LIMIT 1;

SET @variation_tadakick_id = NULL;
SELECT @variation_tadakick_id := id FROM product_variations WHERE product_id = @product_tadakick_id LIMIT 1;

INSERT INTO product_variations (id, product_id, shop_id, name, retail_price, is_composite, created_at, updated_at)
SELECT 
    CONCAT('variation-tadakick-', UNIX_TIMESTAMP()),
    @product_tadakick_id,
    1,
    'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim',
    250000,
    0,
    NOW(),
    NOW()
WHERE @variation_tadakick_id IS NULL;

SELECT @variation_tadakick_id := id FROM product_variations WHERE product_id = @product_tadakick_id ORDER BY created_at DESC LIMIT 1;

-- Kiểm tra tất cả các biến trước khi insert orders
SELECT 
    @user_son_id AS user_son_id,
    @customer_id AS customer_id,
    @product_testofe_id AS product_testofe_id,
    @variation_testofe_id AS variation_testofe_id,
    @product_betazinc_id AS product_betazinc_id,
    @variation_betazinc_id AS variation_betazinc_id,
    @product_duraject_id AS product_duraject_id,
    @variation_duraject_id AS variation_duraject_id,
    @product_fluotin_id AS product_fluotin_id,
    @variation_fluotin_id AS variation_fluotin_id,
    @product_tadakick_id AS product_tadakick_id,
    @variation_tadakick_id AS variation_tadakick_id;

-- =============================================
-- BƯỚC 4: Tạo 6 đơn hàng
-- =============================================

-- Đơn hàng 1: Ngày 2/1/2024 - TESTOFE PRO x2, BETA ZINC MAX x1, Duraject 60 x2
INSERT IGNORE INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
VALUES (
    99990001, 1, CONCAT('ORD-TEST-', 99990001), @customer_id, @user_son_id, 3, 'Đã nhận',
    750000, 0, 750000, 750000, 0, 0,
    'A', '0888241102',
    '2024-01-02 10:00:00', '2024-01-02 10:00:00', 0, NULL
);

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
VALUES
    (99990001, @product_testofe_id, @variation_testofe_id, 'TESTOFE PRO', 2, 100000, 0),
    (99990001, @product_betazinc_id, @variation_betazinc_id, 'BETA ZINC MAX', 1, 150000, 0),
    (99990001, @product_duraject_id, @variation_duraject_id, 'Duraject 60', 2, 200000, 0);

-- Đơn hàng 2: Ngày 2/2/2024 - TESTOFE PRO x1, BETA ZINC MAX x1, FLUOTIN 20 x3, Tadakick 20 x2
INSERT IGNORE INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
VALUES (
    99990002, 1, CONCAT('ORD-TEST-', 99990002), @customer_id, @user_son_id, 3, 'Đã nhận',
    1240000, 0, 1240000, 1240000, 0, 0,
    'A', '0888241102',
    '2024-02-02 10:00:00', '2024-02-02 10:00:00', 0, NULL
);

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
VALUES
    (99990002, @product_testofe_id, @variation_testofe_id, 'TESTOFE PRO', 1, 100000, 0),
    (99990002, @product_betazinc_id, @variation_betazinc_id, 'BETA ZINC MAX', 1, 150000, 0),
    (99990002, @product_fluotin_id, @variation_fluotin_id, 'FLUOTIN 20 (H/100v)-VN', 3, 180000, 0),
    (99990002, @product_tadakick_id, @variation_tadakick_id, 'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim', 2, 250000, 0);

-- Đơn hàng 3: Ngày 2/3/2024 - TESTOFE PRO x1
INSERT IGNORE INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
VALUES (
    99990003, 1, CONCAT('ORD-TEST-', 99990003), @customer_id, @user_son_id, 3, 'Đã nhận',
    100000, 0, 100000, 100000, 0, 0,
    'A', '0888241102',
    '2024-03-02 10:00:00', '2024-03-02 10:00:00', 0, NULL
);

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
VALUES
    (99990003, @product_testofe_id, @variation_testofe_id, 'TESTOFE PRO', 1, 100000, 0);

-- Đơn hàng 4: Ngày 2/4/2024 - TESTOFE PRO x1, BETA ZINC MAX x1, FLUOTIN 20 x3, Tadakick 20 x2
INSERT IGNORE INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
VALUES (
    99990004, 1, CONCAT('ORD-TEST-', 99990004), @customer_id, @user_son_id, 3, 'Đã nhận',
    1240000, 0, 1240000, 1240000, 0, 0,
    'A', '0888241102',
    '2024-04-02 10:00:00', '2024-04-02 10:00:00', 0, NULL
);

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
VALUES
    (99990004, @product_testofe_id, @variation_testofe_id, 'TESTOFE PRO', 1, 100000, 0),
    (99990004, @product_betazinc_id, @variation_betazinc_id, 'BETA ZINC MAX', 1, 150000, 0),
    (99990004, @product_fluotin_id, @variation_fluotin_id, 'FLUOTIN 20 (H/100v)-VN', 3, 180000, 0),
    (99990004, @product_tadakick_id, @variation_tadakick_id, 'Tadakick 20 ( Tadalafil 20mg) Hộp 2 vỉ x 2 viên nén bao phim', 2, 250000, 0);

-- Đơn hàng 5: Ngày 2/5/2024 - TESTOFE PRO x2, BETA ZINC MAX x1, Duraject 60 x2
INSERT IGNORE INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
VALUES (
    99990005, 1, CONCAT('ORD-TEST-', 99990005), @customer_id, @user_son_id, 3, 'Đã nhận',
    750000, 0, 750000, 750000, 0, 0,
    'A', '0888241102',
    '2024-05-02 10:00:00', '2024-05-02 10:00:00', 0, NULL
);

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
VALUES
    (99990005, @product_testofe_id, @variation_testofe_id, 'TESTOFE PRO', 2, 100000, 0),
    (99990005, @product_betazinc_id, @variation_betazinc_id, 'BETA ZINC MAX', 1, 150000, 0),
    (99990005, @product_duraject_id, @variation_duraject_id, 'Duraject 60', 2, 200000, 0);

-- Đơn hàng 6: Ngày 2/6/2024 - TESTOFE PRO x1
INSERT IGNORE INTO orders (
    id, shop_id, order_code, customer_id, creator_id, status, status_name,
    total_price, shipping_fee, cod, money_to_collect, total_discount, tax,
    shipping_full_name, shipping_phone_number,
    inserted_at, updated_at, tick, lt_type
)
VALUES (
    99990006, 1, CONCAT('ORD-TEST-', 99990006), @customer_id, @user_son_id, 3, 'Đã nhận',
    100000, 0, 100000, 100000, 0, 0,
    'A', '0888241102',
    '2024-06-02 10:00:00', '2024-06-02 10:00:00', 0, NULL
);

INSERT INTO order_items (order_id, product_id, variation_id, variation_name, quantity, retail_price, total_discount)
VALUES
    (99990006, @product_testofe_id, @variation_testofe_id, 'TESTOFE PRO', 1, 100000, 0);

-- =============================================
-- KẾT QUẢ
-- =============================================
SELECT '✅ Đã thêm dữ liệu test thành công!' AS Result;
SELECT CONCAT('User ID: ', IFNULL(@user_son_id, 'NULL')) AS UserInfo;
SELECT CONCAT('Customer ID: ', IFNULL(@customer_id, 'NULL')) AS CustomerInfo;
SELECT COUNT(*) AS TotalOrders FROM orders WHERE id BETWEEN 99990001 AND 99990006;
SELECT COUNT(*) AS TotalOrderItems FROM order_items WHERE order_id BETWEEN 99990001 AND 99990006;
