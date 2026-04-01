-- =============================================
-- Script sửa định dạng các cột trong database
-- PostgreSQL
-- =============================================
-- Script này sẽ sửa các cột có định dạng sai

-- Bảng orders
-- Sửa các cột ID có thể là string thay vì number
ALTER TABLE orders 
    ALTER COLUMN customer_id TYPE TEXT,
    ALTER COLUMN shop_customer_address_id TYPE TEXT,
    ALTER COLUMN creator_id TYPE TEXT,
    ALTER COLUMN last_editor_id TYPE TEXT,
    ALTER COLUMN assigning_care_id TYPE TEXT,
    ALTER COLUMN assigning_seller_id TYPE TEXT,
    ALTER COLUMN lock_order_by_user TYPE TEXT,
    ALTER COLUMN marketer_id TYPE TEXT,
    ALTER COLUMN warehouse_id TYPE TEXT,
    ALTER COLUMN marketplace_id TYPE TEXT,
    ALTER COLUMN conversation_id TYPE TEXT;

-- Đảm bảo custom_id là TEXT (nếu chưa phải)
ALTER TABLE orders 
    ALTER COLUMN custom_id TYPE TEXT;

-- Đảm bảo order_sn là TEXT
ALTER TABLE orders 
    ALTER COLUMN order_sn TYPE TEXT;

-- Bảng customers
-- Sửa các cột ID có thể là string
ALTER TABLE customers 
    ALTER COLUMN customer_id TYPE TEXT,
    ALTER COLUMN assigned_user_id TYPE TEXT,
    ALTER COLUMN level_id TYPE TEXT,
    ALTER COLUMN referral_code TYPE TEXT,
    ALTER COLUMN fb_id TYPE TEXT;

-- Bảng products
-- Sửa pancake_id có thể là string (nếu API trả về string)
-- Nhưng để nguyên BIGINT vì entity định nghĩa là long

-- Lưu ý: Nếu có lỗi khi chạy script này do dữ liệu không tương thích,
-- cần xóa dữ liệu cũ trước hoặc convert dữ liệu

