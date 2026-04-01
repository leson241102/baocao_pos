-- Script thêm các columns còn thiếu vào bảng orders
-- Chạy script này nếu bảng đã tồn tại nhưng thiếu columns

-- Kiểm tra và thêm columns nếu chưa có
DO $$
BEGIN
    -- Thông tin cơ bản
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'account') THEN
        ALTER TABLE orders ADD COLUMN account VARCHAR(50);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'account_name') THEN
        ALTER TABLE orders ADD COLUMN account_name VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'display_id') THEN
        ALTER TABLE orders ADD COLUMN display_id INTEGER;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'custom_id') THEN
        ALTER TABLE orders ADD COLUMN custom_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'system_id') THEN
        ALTER TABLE orders ADD COLUMN system_id INTEGER;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'order_sn') THEN
        ALTER TABLE orders ADD COLUMN order_sn VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'order_currency') THEN
        ALTER TABLE orders ADD COLUMN order_currency VARCHAR(10);
    END IF;
    
    -- Trạng thái
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'status_name') THEN
        ALTER TABLE orders ADD COLUMN status_name VARCHAR(100);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'sub_status') THEN
        ALTER TABLE orders ADD COLUMN sub_status INTEGER;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_locked') THEN
        ALTER TABLE orders ADD COLUMN is_locked BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_free_shipping') THEN
        ALTER TABLE orders ADD COLUMN is_free_shipping BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_from_ecommerce') THEN
        ALTER TABLE orders ADD COLUMN is_from_ecommerce BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_linked_partner') THEN
        ALTER TABLE orders ADD COLUMN is_linked_partner BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_live_shopping') THEN
        ALTER TABLE orders ADD COLUMN is_live_shopping BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_livestream') THEN
        ALTER TABLE orders ADD COLUMN is_livestream BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'is_smc') THEN
        ALTER TABLE orders ADD COLUMN is_smc BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'received_at_shop') THEN
        ALTER TABLE orders ADD COLUMN received_at_shop BOOLEAN DEFAULT FALSE;
    END IF;
    
    -- Thông tin khách hàng
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'shop_customer_id') THEN
        ALTER TABLE orders ADD COLUMN shop_customer_id UUID;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'shop_customer_address_id') THEN
        ALTER TABLE orders ADD COLUMN shop_customer_address_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'duplicated_customer') THEN
        ALTER TABLE orders ADD COLUMN duplicated_customer BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'duplicated_phone') THEN
        ALTER TABLE orders ADD COLUMN duplicated_phone BOOLEAN DEFAULT FALSE;
    END IF;
    
    -- Thông tin người tạo/chỉnh sửa
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'creator_id') THEN
        ALTER TABLE orders ADD COLUMN creator_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'last_editor_id') THEN
        ALTER TABLE orders ADD COLUMN last_editor_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'assigning_care_id') THEN
        ALTER TABLE orders ADD COLUMN assigning_care_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'assigning_seller_id') THEN
        ALTER TABLE orders ADD COLUMN assigning_seller_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'lock_order_by_user') THEN
        ALTER TABLE orders ADD COLUMN lock_order_by_user VARCHAR(255);
    END IF;
    
    -- Thông tin marketer
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'marketer_id') THEN
        ALTER TABLE orders ADD COLUMN marketer_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'pke_mkter') THEN
        ALTER TABLE orders ADD COLUMN pke_mkter VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'post_id') THEN
        ALTER TABLE orders ADD COLUMN post_id TEXT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'page_id') THEN
        ALTER TABLE orders ADD COLUMN page_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'order_sources') THEN
        ALTER TABLE orders ADD COLUMN order_sources VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'ads_source') THEN
        ALTER TABLE orders ADD COLUMN ads_source VARCHAR(255);
    END IF;
    
    -- Thông tin vận chuyển
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'partner_id') THEN
        ALTER TABLE orders ADD COLUMN partner_id INTEGER;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'partner_fee') THEN
        ALTER TABLE orders ADD COLUMN partner_fee BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'shipping_fee') THEN
        ALTER TABLE orders ADD COLUMN shipping_fee BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'cost_surcharge') THEN
        ALTER TABLE orders ADD COLUMN cost_surcharge BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'surcharge') THEN
        ALTER TABLE orders ADD COLUMN surcharge BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'customer_pay_fee') THEN
        ALTER TABLE orders ADD COLUMN customer_pay_fee BOOLEAN DEFAULT FALSE;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'tracking_link') THEN
        ALTER TABLE orders ADD COLUMN tracking_link TEXT;
    END IF;
    
    -- Thông tin thanh toán
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'cash') THEN
        ALTER TABLE orders ADD COLUMN cash BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'cod') THEN
        ALTER TABLE orders ADD COLUMN cod BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'transfer_money') THEN
        ALTER TABLE orders ADD COLUMN transfer_money BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'charged_by_card') THEN
        ALTER TABLE orders ADD COLUMN charged_by_card BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'charged_by_fundiin') THEN
        ALTER TABLE orders ADD COLUMN charged_by_fundiin BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'charged_by_kredivo') THEN
        ALTER TABLE orders ADD COLUMN charged_by_kredivo BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'charged_by_momo') THEN
        ALTER TABLE orders ADD COLUMN charged_by_momo BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'charged_by_qrpay') THEN
        ALTER TABLE orders ADD COLUMN charged_by_qrpay BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'charged_by_vnpay') THEN
        ALTER TABLE orders ADD COLUMN charged_by_vnpay BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'money_to_collect') THEN
        ALTER TABLE orders ADD COLUMN money_to_collect BIGINT;
    END IF;
    
    -- Giá trị đơn hàng
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'total_discount') THEN
        ALTER TABLE orders ADD COLUMN total_discount BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'discount') THEN
        ALTER TABLE orders ADD COLUMN discount BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'discount_by_customer_level') THEN
        ALTER TABLE orders ADD COLUMN discount_by_customer_level BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'tax') THEN
        ALTER TABLE orders ADD COLUMN tax BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'fee_marketplace') THEN
        ALTER TABLE orders ADD COLUMN fee_marketplace BIGINT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'total_quantity') THEN
        ALTER TABLE orders ADD COLUMN total_quantity INTEGER;
    END IF;
    
    -- Thông tin khác
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'conversation_id') THEN
        ALTER TABLE orders ADD COLUMN conversation_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'warehouse_id') THEN
        ALTER TABLE orders ADD COLUMN warehouse_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'shop_id') THEN
        ALTER TABLE orders ADD COLUMN shop_id INTEGER;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'shop_partner_id') THEN
        ALTER TABLE orders ADD COLUMN shop_partner_id INTEGER;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'marketplace_id') THEN
        ALTER TABLE orders ADD COLUMN marketplace_id VARCHAR(255);
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'printing_count') THEN
        ALTER TABLE orders ADD COLUMN printing_count INTEGER DEFAULT 0;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'returned_reason') THEN
        ALTER TABLE orders ADD COLUMN returned_reason INTEGER;
    END IF;
    
    -- Thời gian
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'inserted_at') THEN
        ALTER TABLE orders ADD COLUMN inserted_at TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'last_update_status_at') THEN
        ALTER TABLE orders ADD COLUMN last_update_status_at TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'estimate_delivery_date') THEN
        ALTER TABLE orders ADD COLUMN estimate_delivery_date TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'paid_at') THEN
        ALTER TABLE orders ADD COLUMN paid_at TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'picked_up_at') THEN
        ALTER TABLE orders ADD COLUMN picked_up_at TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'time_assign_care') THEN
        ALTER TABLE orders ADD COLUMN time_assign_care TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'time_assign_marketer') THEN
        ALTER TABLE orders ADD COLUMN time_assign_marketer TIMESTAMP;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'time_send_partner') THEN
        ALTER TABLE orders ADD COLUMN time_send_partner TIMESTAMP;
    END IF;
    
    -- Ghi chú
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'note') THEN
        ALTER TABLE orders ADD COLUMN note TEXT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'note_print') THEN
        ALTER TABLE orders ADD COLUMN note_print TEXT;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'note_image') THEN
        ALTER TABLE orders ADD COLUMN note_image TEXT[];
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'bank_transfer_images') THEN
        ALTER TABLE orders ADD COLUMN bank_transfer_images TEXT[];
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'order_returned_ids') THEN
        ALTER TABLE orders ADD COLUMN order_returned_ids TEXT;
    END IF;
    
    -- JSONB columns
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'items') THEN
        ALTER TABLE orders ADD COLUMN items JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'shipping_address') THEN
        ALTER TABLE orders ADD COLUMN shipping_address JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'partner') THEN
        ALTER TABLE orders ADD COLUMN partner JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'customer') THEN
        ALTER TABLE orders ADD COLUMN customer JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'creator') THEN
        ALTER TABLE orders ADD COLUMN creator JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'last_editor') THEN
        ALTER TABLE orders ADD COLUMN last_editor JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'marketer') THEN
        ALTER TABLE orders ADD COLUMN marketer JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'assigning_care') THEN
        ALTER TABLE orders ADD COLUMN assigning_care JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'assigning_seller') THEN
        ALTER TABLE orders ADD COLUMN assigning_seller JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'warehouse_info') THEN
        ALTER TABLE orders ADD COLUMN warehouse_info JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'histories') THEN
        ALTER TABLE orders ADD COLUMN histories JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'status_history') THEN
        ALTER TABLE orders ADD COLUMN status_history JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'tags') THEN
        ALTER TABLE orders ADD COLUMN tags JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'activated_combo_products') THEN
        ALTER TABLE orders ADD COLUMN activated_combo_products JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'activated_promotion_advances') THEN
        ALTER TABLE orders ADD COLUMN activated_promotion_advances JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'additional_info') THEN
        ALTER TABLE orders ADD COLUMN additional_info JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'advanced_platform_fee') THEN
        ALTER TABLE orders ADD COLUMN advanced_platform_fee JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'bank_payments') THEN
        ALTER TABLE orders ADD COLUMN bank_payments JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'call_laters') THEN
        ALTER TABLE orders ADD COLUMN call_laters JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'customer_referral_code') THEN
        ALTER TABLE orders ADD COLUMN customer_referral_code JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'free_products_priced_between_approx') THEN
        ALTER TABLE orders ADD COLUMN free_products_priced_between_approx JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'invoice_info_list') THEN
        ALTER TABLE orders ADD COLUMN invoice_info_list JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'payment_purchase_histories') THEN
        ALTER TABLE orders ADD COLUMN payment_purchase_histories JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'prepaid_by_point') THEN
        ALTER TABLE orders ADD COLUMN prepaid_by_point JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'reports_by_phone') THEN
        ALTER TABLE orders ADD COLUMN reports_by_phone JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'reward_points_for_old_customers') THEN
        ALTER TABLE orders ADD COLUMN reward_points_for_old_customers JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'viewing') THEN
        ALTER TABLE orders ADD COLUMN viewing JSONB;
    END IF;
    
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'einvoices') THEN
        ALTER TABLE orders ADD COLUMN einvoices JSONB;
    END IF;
    
    -- Sửa kiểu dữ liệu nếu cần
    -- Nếu status là string, đổi thành integer
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'status' AND data_type = 'character varying') THEN
        ALTER TABLE orders ALTER COLUMN status TYPE INTEGER USING status::INTEGER;
    END IF;
    
    -- Nếu total_price là decimal, đổi thành bigint
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'total_price' AND data_type = 'numeric') THEN
        ALTER TABLE orders ALTER COLUMN total_price TYPE BIGINT USING total_price::BIGINT;
    END IF;
    
    -- Nếu customer_id là bigint, đổi thành varchar
    IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'orders' AND column_name = 'customer_id' AND data_type = 'bigint') THEN
        ALTER TABLE orders ALTER COLUMN customer_id TYPE VARCHAR(255) USING customer_id::TEXT;
    END IF;
    
    RAISE NOTICE 'Đã thêm/xử lý các columns còn thiếu vào bảng orders';
END $$;

