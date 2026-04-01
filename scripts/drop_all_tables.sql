-- =============================================
-- Script xóa tất cả bảng và dữ liệu trong database
-- PostgreSQL
-- =============================================
-- CẢNH BÁO: Script này sẽ XÓA TẤT CẢ dữ liệu trong database!
-- Chỉ chạy khi bạn muốn reset hoàn toàn database

-- Xóa các bảng theo thứ tự để tránh lỗi foreign key
-- (CASCADE sẽ tự động xóa các bảng phụ thuộc)

-- Xóa các bảng con trước (có foreign key)
DROP TABLE IF EXISTS order_einvoices CASCADE;
DROP TABLE IF EXISTS order_viewings CASCADE;
DROP TABLE IF EXISTS order_reward_points CASCADE;
DROP TABLE IF EXISTS order_reports_by_phones CASCADE;
DROP TABLE IF EXISTS order_prepaid_by_points CASCADE;
DROP TABLE IF EXISTS order_payment_purchase_histories CASCADE;
DROP TABLE IF EXISTS order_invoice_infos CASCADE;
DROP TABLE IF EXISTS order_free_products CASCADE;
DROP TABLE IF EXISTS order_customer_referral_codes CASCADE;
DROP TABLE IF EXISTS order_call_laters CASCADE;
DROP TABLE IF EXISTS order_bank_payments CASCADE;
DROP TABLE IF EXISTS order_advanced_platform_fees CASCADE;
DROP TABLE IF EXISTS order_additional_infos CASCADE;
DROP TABLE IF EXISTS order_activated_promotion_advances CASCADE;
DROP TABLE IF EXISTS order_activated_combo_products CASCADE;
DROP TABLE IF EXISTS order_tags CASCADE;
DROP TABLE IF EXISTS order_status_histories CASCADE;
DROP TABLE IF EXISTS order_histories CASCADE;
DROP TABLE IF EXISTS order_warehouses CASCADE;
DROP TABLE IF EXISTS order_assigning_sellers CASCADE;
DROP TABLE IF EXISTS order_assigning_cares CASCADE;
DROP TABLE IF EXISTS order_marketers CASCADE;
DROP TABLE IF EXISTS order_last_editors CASCADE;
DROP TABLE IF EXISTS order_creators CASCADE;
DROP TABLE IF EXISTS order_customers CASCADE;
DROP TABLE IF EXISTS order_partners CASCADE;
DROP TABLE IF EXISTS order_shipping_addresses CASCADE;
DROP TABLE IF EXISTS order_items CASCADE;
DROP TABLE IF EXISTS customer_addresses CASCADE;

-- Xóa bảng chính
DROP TABLE IF EXISTS orders CASCADE;
DROP TABLE IF EXISTS customers CASCADE;
DROP TABLE IF EXISTS products CASCADE;
DROP TABLE IF EXISTS sync_logs CASCADE;

-- Xóa các sequences nếu có
DROP SEQUENCE IF EXISTS orders_id_seq CASCADE;
DROP SEQUENCE IF EXISTS order_items_id_seq CASCADE;
DROP SEQUENCE IF EXISTS customers_id_seq CASCADE;
DROP SEQUENCE IF EXISTS customer_addresses_id_seq CASCADE;
DROP SEQUENCE IF EXISTS products_id_seq CASCADE;
DROP SEQUENCE IF EXISTS sync_logs_id_seq CASCADE;

-- Xóa các indexes nếu còn sót lại
DROP INDEX IF EXISTS idx_orders_pancake_id CASCADE;
DROP INDEX IF EXISTS idx_orders_customer_id CASCADE;
DROP INDEX IF EXISTS idx_orders_status CASCADE;
DROP INDEX IF EXISTS idx_orders_updated_at CASCADE;
DROP INDEX IF EXISTS idx_orders_inserted_at CASCADE;
DROP INDEX IF EXISTS idx_orders_shop_id CASCADE;
DROP INDEX IF EXISTS idx_order_items_order_id CASCADE;
DROP INDEX IF EXISTS idx_order_items_product_id CASCADE;
DROP INDEX IF EXISTS idx_customers_pancake_id CASCADE;
DROP INDEX IF EXISTS idx_customers_customer_id CASCADE;
DROP INDEX IF EXISTS idx_customers_fb_id CASCADE;
DROP INDEX IF EXISTS idx_customers_last_order_at CASCADE;
DROP INDEX IF EXISTS idx_customer_addresses_customer_id CASCADE;
DROP INDEX IF EXISTS idx_products_pancake_id CASCADE;
DROP INDEX IF EXISTS idx_products_product_id CASCADE;
DROP INDEX IF EXISTS idx_products_sku CASCADE;
DROP INDEX IF EXISTS idx_sync_logs_sync_name CASCADE;
DROP INDEX IF EXISTS idx_sync_logs_started_at CASCADE;

