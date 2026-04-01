-- =============================================
-- Script xóa TẤT CẢ bảng và dữ liệu trong database
-- PostgreSQL - Xóa cả schema cũ và mới
-- =============================================
-- CẢNH BÁO: Script này sẽ XÓA TẤT CẢ dữ liệu trong database!

-- Xóa TẤT CẢ bảng bằng cách dùng DO block để xóa tất cả bảng trong schema public
DO $$
DECLARE
    r RECORD;
BEGIN
    -- Xóa tất cả bảng trong schema public
    FOR r IN (SELECT tablename FROM pg_tables WHERE schemaname = 'public') LOOP
        EXECUTE 'DROP TABLE IF EXISTS ' || quote_ident(r.tablename) || ' CASCADE';
    END LOOP;
    
    -- Xóa tất cả sequences
    FOR r IN (SELECT sequence_name FROM information_schema.sequences WHERE sequence_schema = 'public') LOOP
        EXECUTE 'DROP SEQUENCE IF EXISTS ' || quote_ident(r.sequence_name) || ' CASCADE';
    END LOOP;
END $$;

-- Xóa các sequences nếu có
DROP SEQUENCE IF EXISTS channels_id_seq CASCADE;
DROP SEQUENCE IF EXISTS sync_logs_id_seq CASCADE;

-- Xóa các indexes nếu còn sót lại
DROP INDEX IF EXISTS idx_users_pancake_user_id CASCADE;
DROP INDEX IF EXISTS idx_users_email CASCADE;
DROP INDEX IF EXISTS idx_channels_code CASCADE;
DROP INDEX IF EXISTS idx_pages_pancake_page_id CASCADE;
DROP INDEX IF EXISTS idx_pages_channel_id CASCADE;
DROP INDEX IF EXISTS idx_customers_pancake_cus_id CASCADE;
DROP INDEX IF EXISTS idx_customers_phone CASCADE;
DROP INDEX IF EXISTS idx_customers_facebook_id CASCADE;
DROP INDEX IF EXISTS idx_products_pancake_product_id CASCADE;
DROP INDEX IF EXISTS idx_products_sku CASCADE;
DROP INDEX IF EXISTS idx_orders_pancake_order_id CASCADE;
DROP INDEX IF EXISTS idx_orders_customer_id CASCADE;
DROP INDEX IF EXISTS idx_orders_user_id CASCADE;
DROP INDEX IF EXISTS idx_orders_page_id CASCADE;
DROP INDEX IF EXISTS idx_orders_channel_id CASCADE;
DROP INDEX IF EXISTS idx_orders_status CASCADE;
DROP INDEX IF EXISTS idx_orders_created_at CASCADE;
DROP INDEX IF EXISTS idx_order_items_order_id CASCADE;
DROP INDEX IF EXISTS idx_order_items_product_id CASCADE;
DROP INDEX IF EXISTS idx_payments_order_id CASCADE;
DROP INDEX IF EXISTS idx_payments_method CASCADE;
DROP INDEX IF EXISTS idx_shipping_order_id CASCADE;
DROP INDEX IF EXISTS idx_shipping_tracking_code CASCADE;
DROP INDEX IF EXISTS idx_shipping_status CASCADE;
DROP INDEX IF EXISTS idx_order_status_history_order_id CASCADE;
DROP INDEX IF EXISTS idx_order_status_history_changed_at CASCADE;
DROP INDEX IF EXISTS idx_conversations_pancake_conversation_id CASCADE;
DROP INDEX IF EXISTS idx_conversations_customer_id CASCADE;
DROP INDEX IF EXISTS idx_conversations_page_id CASCADE;
DROP INDEX IF EXISTS idx_messages_conversation_id CASCADE;
DROP INDEX IF EXISTS idx_messages_created_at CASCADE;
DROP INDEX IF EXISTS idx_tags_name CASCADE;
DROP INDEX IF EXISTS idx_order_tags_order_id CASCADE;
DROP INDEX IF EXISTS idx_order_tags_tag_id CASCADE;
DROP INDEX IF EXISTS idx_customer_tags_customer_id CASCADE;
DROP INDEX IF EXISTS idx_customer_tags_tag_id CASCADE;
DROP INDEX IF EXISTS idx_sync_logs_sync_name CASCADE;
DROP INDEX IF EXISTS idx_sync_logs_started_at CASCADE;

