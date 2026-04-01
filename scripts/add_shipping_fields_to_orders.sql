-- =============================================
-- Script thêm các cột shipping_full_name và shipping_phone_number vào bảng orders
-- =============================================

-- Thêm cột shipping_full_name nếu chưa có
ALTER TABLE orders 
ADD COLUMN IF NOT EXISTS shipping_full_name VARCHAR(255) NULL;

-- Thêm cột shipping_phone_number nếu chưa có
ALTER TABLE orders 
ADD COLUMN IF NOT EXISTS shipping_phone_number VARCHAR(20) NULL;

-- Tạo index để tăng tốc độ tìm kiếm
CREATE INDEX IF NOT EXISTS idx_orders_shipping_full_name ON orders(shipping_full_name);
CREATE INDEX IF NOT EXISTS idx_orders_shipping_phone_number ON orders(shipping_phone_number);

