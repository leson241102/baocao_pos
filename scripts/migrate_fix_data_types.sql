-- =============================================
-- Migration Script: Fix Data Types
-- Cập nhật kiểu dữ liệu để match với Entity và Model
-- =============================================

-- Lưu ý: Chạy script này nếu database đã có dữ liệu và cần cập nhật schema
-- Nếu database mới, chỉ cần chạy create_database_normalized.sql

BEGIN;

-- =============================================
-- 1. Cập nhật order_items: Bỏ DEFAULT 0 cho các trường nullable
-- =============================================

-- Kiểm tra xem có cần alter không (chỉ alter nếu column có DEFAULT)
DO $$
BEGIN
    -- Bỏ DEFAULT cho returned_count nếu có
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'order_items' 
        AND column_name = 'returned_count' 
        AND column_default IS NOT NULL
    ) THEN
        ALTER TABLE order_items ALTER COLUMN returned_count DROP DEFAULT;
    END IF;

    -- Bỏ DEFAULT cho return_quantity nếu có
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'order_items' 
        AND column_name = 'return_quantity' 
        AND column_default IS NOT NULL
    ) THEN
        ALTER TABLE order_items ALTER COLUMN return_quantity DROP DEFAULT;
    END IF;

    -- Bỏ DEFAULT cho returning_quantity nếu có
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'order_items' 
        AND column_name = 'returning_quantity' 
        AND column_default IS NOT NULL
    ) THEN
        ALTER TABLE order_items ALTER COLUMN returning_quantity DROP DEFAULT;
    END IF;

    -- Bỏ DEFAULT cho exchange_count nếu có
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'order_items' 
        AND column_name = 'exchange_count' 
        AND column_default IS NOT NULL
    ) THEN
        ALTER TABLE order_items ALTER COLUMN exchange_count DROP DEFAULT;
    END IF;
END $$;

-- =============================================
-- 2. Đảm bảo measure_group_id là BIGINT (không phải INTEGER)
-- =============================================

DO $$
BEGIN
    -- Kiểm tra và alter nếu cần
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'order_items' 
        AND column_name = 'measure_group_id' 
        AND data_type = 'integer'
    ) THEN
        ALTER TABLE order_items ALTER COLUMN measure_group_id TYPE BIGINT;
    END IF;
END $$;

-- =============================================
-- 3. Đảm bảo returned_count có thể NULL
-- =============================================

DO $$
BEGIN
    -- Kiểm tra và alter nếu cần
    IF EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'order_items' 
        AND column_name = 'returned_count' 
        AND is_nullable = 'NO'
    ) THEN
        ALTER TABLE order_items ALTER COLUMN returned_count DROP NOT NULL;
    END IF;
END $$;

-- =============================================
-- 4. Kiểm tra và log kết quả
-- =============================================

DO $$
DECLARE
    v_returned_count_type TEXT;
    v_returned_count_nullable TEXT;
    v_measure_group_id_type TEXT;
BEGIN
    SELECT data_type, is_nullable 
    INTO v_returned_count_type, v_returned_count_nullable
    FROM information_schema.columns 
    WHERE table_name = 'order_items' 
    AND column_name = 'returned_count';

    SELECT data_type 
    INTO v_measure_group_id_type
    FROM information_schema.columns 
    WHERE table_name = 'order_items' 
    AND column_name = 'measure_group_id';

    RAISE NOTICE 'Order Items Schema Check:';
    RAISE NOTICE '  returned_count: type=%, nullable=%', v_returned_count_type, v_returned_count_nullable;
    RAISE NOTICE '  measure_group_id: type=%', v_measure_group_id_type;
END $$;

COMMIT;

-- =============================================
-- 5. Thêm các trường Shopify nếu chưa có
-- =============================================

DO $$
BEGIN
    -- Thêm shopify_order_id nếu chưa có
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'orders' 
        AND column_name = 'shopify_order_id'
    ) THEN
        ALTER TABLE orders ADD COLUMN shopify_order_id TEXT;
        RAISE NOTICE 'Đã thêm cột shopify_order_id';
    END IF;

    -- Thêm shopify_draft_order_id nếu chưa có
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'orders' 
        AND column_name = 'shopify_draft_order_id'
    ) THEN
        ALTER TABLE orders ADD COLUMN shopify_draft_order_id TEXT;
        RAISE NOTICE 'Đã thêm cột shopify_draft_order_id';
    END IF;

    -- Thêm shopify_abandon_checkout_id nếu chưa có
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'orders' 
        AND column_name = 'shopify_abandon_checkout_id'
    ) THEN
        ALTER TABLE orders ADD COLUMN shopify_abandon_checkout_id INTEGER;
        RAISE NOTICE 'Đã thêm cột shopify_abandon_checkout_id';
    END IF;
END $$;

-- =============================================
-- Kết thúc migration
-- =============================================

