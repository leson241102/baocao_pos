-- =============================================
-- Script xóa TẤT CẢ bảng và dữ liệu trong database
-- PostgreSQL - Xóa cả schema cũ và mới
-- =============================================
-- CẢNH BÁO: Script này sẽ XÓA TẤT CẢ dữ liệu trong database!

-- Xóa tất cả bảng theo thứ tự để tránh lỗi foreign key
-- (CASCADE sẽ tự động xóa các bảng phụ thuộc)

-- =============================================
-- Xóa các bảng từ schema cũ (normalized)
-- =============================================

-- Xóa bảng N-N trước
DROP TABLE IF EXISTS customer_tags CASCADE;
DROP TABLE IF EXISTS order_tags CASCADE;
DROP TABLE IF EXISTS order_activated_combo_products CASCADE;
DROP TABLE IF EXISTS order_activated_promotion_advances CASCADE;
DROP TABLE IF EXISTS order_additional_infos CASCADE;
DROP TABLE IF EXISTS order_advanced_platform_fees CASCADE;
DROP TABLE IF EXISTS order_bank_payments CASCADE;
DROP TABLE IF EXISTS order_prepaid_by_points CASCADE;
DROP TABLE IF EXISTS order_payment_purchase_histories CASCADE;

-- Xóa bảng con (có foreign key)
DROP TABLE IF EXISTS messages CASCADE;
DROP TABLE IF EXISTS conversations CASCADE;
DROP TABLE IF EXISTS order_status_histories CASCADE;
DROP TABLE IF EXISTS order_histories CASCADE;
DROP TABLE IF EXISTS order_assigning_sellers CASCADE;
DROP TABLE IF EXISTS order_assigning_cares CASCADE;
DROP TABLE IF EXISTS order_marketers CASCADE;
DROP TABLE IF EXISTS order_last_editors CASCADE;
DROP TABLE IF EXISTS order_creators CASCADE;
DROP TABLE IF EXISTS order_customers CASCADE;
DROP TABLE IF EXISTS order_partners CASCADE;
DROP TABLE IF EXISTS order_warehouses CASCADE;
DROP TABLE IF EXISTS order_shipping_addresses CASCADE;
DROP TABLE IF EXISTS order_items CASCADE;
DROP TABLE IF EXISTS customer_notes CASCADE;
DROP TABLE IF EXISTS customer_addresses CASCADE;

-- Xóa bảng chính
DROP TABLE IF EXISTS orders CASCADE;
DROP TABLE IF EXISTS tags CASCADE;
DROP TABLE IF EXISTS products CASCADE;
DROP TABLE IF EXISTS customers CASCADE;
DROP TABLE IF EXISTS pages CASCADE;
DROP TABLE IF EXISTS channels CASCADE;
DROP TABLE IF EXISTS users CASCADE;
DROP TABLE IF EXISTS sync_logs CASCADE;

-- =============================================
-- Xóa các bảng từ schema mới (simple) - nếu có
-- =============================================
-- (Các bảng này có thể đã bị xóa ở trên, nhưng để chắc chắn)

DROP TABLE IF EXISTS shipping CASCADE;
DROP TABLE IF EXISTS payments CASCADE;
DROP TABLE IF EXISTS order_status_history CASCADE;

-- =============================================
-- Xóa các sequences nếu có
-- =============================================
DROP SEQUENCE IF EXISTS channels_id_seq CASCADE;
DROP SEQUENCE IF EXISTS sync_logs_id_seq CASCADE;
DROP SEQUENCE IF EXISTS customers_id_seq CASCADE;
DROP SEQUENCE IF EXISTS products_id_seq CASCADE;
DROP SEQUENCE IF EXISTS orders_id_seq CASCADE;
DROP SEQUENCE IF EXISTS order_items_id_seq CASCADE;

-- =============================================
-- Xóa tất cả indexes (sẽ được tạo lại khi tạo bảng mới)
-- =============================================
-- PostgreSQL tự động xóa indexes khi xóa bảng, nhưng để chắc chắn:
DO $$
DECLARE
    r RECORD;
BEGIN
    FOR r IN (SELECT tablename FROM pg_tables WHERE schemaname = 'public') LOOP
        EXECUTE 'DROP TABLE IF EXISTS ' || quote_ident(r.tablename) || ' CASCADE';
    END LOOP;
END $$;


