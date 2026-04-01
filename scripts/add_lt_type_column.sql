-- Thêm cột lt_type vào bảng orders
-- FULL = đủ LT (trùng với cấu hình LT)
-- HALF = 1/2 LT (trùng với cấu hình LT 1/2)
-- ODD = lẻ LT (không thuộc combo nào)

ALTER TABLE orders
ADD COLUMN IF NOT EXISTS lt_type ENUM('FULL','HALF','ODD') NULL DEFAULT NULL COMMENT 'Loại LT: FULL (đủ LT), HALF (1/2 LT), ODD (lẻ LT)';

CREATE INDEX IF NOT EXISTS idx_orders_lt_type ON orders(lt_type);

