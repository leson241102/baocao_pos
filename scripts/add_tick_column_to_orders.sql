-- =============================================
-- Script thêm cột tick (boolean) vào bảng orders
-- =============================================

-- Thêm cột tick nếu chưa có
ALTER TABLE orders 
ADD COLUMN IF NOT EXISTS tick BOOLEAN DEFAULT FALSE NULL;

-- Tạo index để tăng tốc độ tìm kiếm
CREATE INDEX IF NOT EXISTS idx_orders_tick ON orders(tick);

