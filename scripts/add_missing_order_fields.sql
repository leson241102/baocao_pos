-- =============================================
-- Script thêm các field còn thiếu vào bảng orders
-- =============================================

-- Thêm các cột mới vào bảng orders
ALTER TABLE orders 
ADD COLUMN IF NOT EXISTS display_id INTEGER,
ADD COLUMN IF NOT EXISTS custom_id VARCHAR(100),
ADD COLUMN IF NOT EXISTS system_id INTEGER,
ADD COLUMN IF NOT EXISTS order_currency VARCHAR(10),
ADD COLUMN IF NOT EXISTS sub_status VARCHAR(50),
ADD COLUMN IF NOT EXISTS status_name VARCHAR(100),
ADD COLUMN IF NOT EXISTS total_quantity INTEGER,
ADD COLUMN IF NOT EXISTS money_to_collect DECIMAL(18,2),
ADD COLUMN IF NOT EXISTS tax DECIMAL(18,2),
ADD COLUMN IF NOT EXISTS fee_marketplace DECIMAL(18,2),
ADD COLUMN IF NOT EXISTS conversation_id VARCHAR(100),
ADD COLUMN IF NOT EXISTS warehouse_id VARCHAR(100),
ADD COLUMN IF NOT EXISTS shop_id INTEGER,
ADD COLUMN IF NOT EXISTS order_sources VARCHAR(100),
ADD COLUMN IF NOT EXISTS order_sources_name VARCHAR(100),
ADD COLUMN IF NOT EXISTS account_name VARCHAR(255),
ADD COLUMN IF NOT EXISTS paid_at TIMESTAMP,
ADD COLUMN IF NOT EXISTS picked_up_at TIMESTAMP,
ADD COLUMN IF NOT EXISTS time_assign_care TIMESTAMP,
ADD COLUMN IF NOT EXISTS time_assign_seller TIMESTAMP,
ADD COLUMN IF NOT EXISTS last_update_status_at TIMESTAMP,
ADD COLUMN IF NOT EXISTS inserted_at TIMESTAMP;

-- Tạo index cho các field quan trọng
CREATE INDEX IF NOT EXISTS idx_orders_display_id ON orders(display_id);
CREATE INDEX IF NOT EXISTS idx_orders_system_id ON orders(system_id);
CREATE INDEX IF NOT EXISTS idx_orders_order_currency ON orders(order_currency);
CREATE INDEX IF NOT EXISTS idx_orders_sub_status ON orders(sub_status);
CREATE INDEX IF NOT EXISTS idx_orders_status_name ON orders(status_name);
CREATE INDEX IF NOT EXISTS idx_orders_order_sources_name ON orders(order_sources_name);
CREATE INDEX IF NOT EXISTS idx_orders_inserted_at ON orders(inserted_at);

