-- =============================================
-- Script xóa TẤT CẢ dữ liệu trong database (giữ lại cấu trúc bảng)
-- PostgreSQL
-- =============================================
-- CẢNH BÁO: Script này sẽ XÓA TẤT CẢ dữ liệu trong database!
-- Chỉ xóa dữ liệu, KHÔNG xóa cấu trúc bảng

-- Xóa dữ liệu theo thứ tự để tránh lỗi foreign key
-- (Xóa bảng con trước, bảng cha sau)

-- Xóa bảng N-N trước
DO $$ 
BEGIN
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'customer_tags') THEN
        TRUNCATE TABLE customer_tags CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'order_tags') THEN
        TRUNCATE TABLE order_tags CASCADE;
    END IF;
END $$;

-- Xóa bảng con (có foreign key)
DO $$ 
BEGIN
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'messages') THEN
        TRUNCATE TABLE messages CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'conversations') THEN
        TRUNCATE TABLE conversations CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'order_status_history') THEN
        TRUNCATE TABLE order_status_history CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'shipping') THEN
        TRUNCATE TABLE shipping CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'payments') THEN
        TRUNCATE TABLE payments CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'order_items') THEN
        TRUNCATE TABLE order_items CASCADE;
    END IF;
END $$;

-- Xóa bảng chính
DO $$ 
BEGIN
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'orders') THEN
        TRUNCATE TABLE orders CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'customers') THEN
        TRUNCATE TABLE customers CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'products') THEN
        TRUNCATE TABLE products CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'pages') THEN
        TRUNCATE TABLE pages CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'users') THEN
        TRUNCATE TABLE users CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'tags') THEN
        TRUNCATE TABLE tags CASCADE;
    END IF;
    IF EXISTS (SELECT FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'sync_logs') THEN
        TRUNCATE TABLE sync_logs CASCADE;
    END IF;
END $$;

-- Reset sequences
DO $$ 
BEGIN
    IF EXISTS (SELECT FROM information_schema.sequences WHERE sequence_schema = 'public' AND sequence_name = 'channels_id_seq') THEN
        ALTER SEQUENCE channels_id_seq RESTART WITH 1;
    END IF;
END $$;

