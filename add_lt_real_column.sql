-- Thêm cột LT_Real vào bảng customers
-- LT_Real: Số lần mua thực tế thuộc combo (LT thực tế)

ALTER TABLE customers
ADD COLUMN IF NOT EXISTS lt_real INT NULL DEFAULT NULL COMMENT 'Số lần mua thực tế thuộc combo (LT thực tế)';

-- Tạo index để tối ưu query
CREATE INDEX IF NOT EXISTS idx_customers_lt_real ON customers(lt_real);

