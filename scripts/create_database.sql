-- =============================================
-- Script tạo Database và các bảng cho Pancake Sync
-- PostgreSQL
-- =============================================

-- Tạo database (chạy với user postgres)
-- CREATE DATABASE pancake_sync;

-- Kết nối vào database pancake_sync
-- \c pancake_sync

-- =============================================
-- Bảng: orders (Đơn hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS orders (
    id BIGSERIAL PRIMARY KEY,
    pancake_id BIGINT UNIQUE NOT NULL,
    
    -- Thông tin cơ bản
    account TEXT,
    account_name TEXT,
    display_id INTEGER,
    custom_id TEXT,
    system_id INTEGER,
    order_sn TEXT,
    order_currency VARCHAR(10),
    
    -- Trạng thái
    status INTEGER,
    status_name VARCHAR(100),
    sub_status INTEGER,
    is_locked BOOLEAN DEFAULT FALSE,
    is_free_shipping BOOLEAN DEFAULT FALSE,
    is_from_ecommerce BOOLEAN DEFAULT FALSE,
    is_linked_partner BOOLEAN DEFAULT FALSE,
    is_live_shopping BOOLEAN DEFAULT FALSE,
    is_livestream BOOLEAN DEFAULT FALSE,
    is_smc BOOLEAN DEFAULT FALSE,
    received_at_shop BOOLEAN DEFAULT FALSE,
    
    -- Thông tin khách hàng
    customer_id TEXT,
    shop_customer_id UUID,
    shop_customer_address_id TEXT,
    duplicated_customer BOOLEAN DEFAULT FALSE,
    duplicated_phone BOOLEAN DEFAULT FALSE,
    
    -- Thông tin người tạo/chỉnh sửa
    creator_id TEXT,
    last_editor_id TEXT,
    assigning_care_id TEXT,
    assigning_seller_id TEXT,
    lock_order_by_user TEXT,
    
    -- Thông tin marketer
    marketer_id TEXT,
    pke_mkter TEXT,
    post_id TEXT,
    page_id TEXT,
    order_sources TEXT,
    ads_source TEXT,
    
    -- Thông tin vận chuyển
    partner_id INTEGER,
    partner_fee BIGINT,
    shipping_fee BIGINT,
    cost_surcharge BIGINT,
    surcharge BIGINT,
    customer_pay_fee BOOLEAN DEFAULT FALSE,
    tracking_link TEXT,
    
    -- Thông tin thanh toán
    cash BIGINT,
    cod BIGINT,
    transfer_money BIGINT,
    charged_by_card BIGINT,
    charged_by_fundiin BIGINT,
    charged_by_kredivo BIGINT,
    charged_by_momo BIGINT,
    charged_by_qrpay BIGINT,
    charged_by_vnpay BIGINT,
    money_to_collect BIGINT,
    
    -- Giá trị đơn hàng
    total_price BIGINT,
    total_discount BIGINT,
    discount BIGINT,
    discount_by_customer_level BIGINT,
    tax BIGINT,
    fee_marketplace BIGINT,
    total_quantity INTEGER,
    
    -- Thông tin khác
    conversation_id TEXT,
    warehouse_id TEXT,
    shop_id INTEGER,
    shop_partner_id INTEGER,
    marketplace_id TEXT,
    printing_count INTEGER DEFAULT 0,
    returned_reason INTEGER,
    
    -- Thời gian
    inserted_at TIMESTAMP,
    updated_at TIMESTAMP,
    last_update_status_at TIMESTAMP,
    estimate_delivery_date TIMESTAMP,
    paid_at TIMESTAMP,
    picked_up_at TIMESTAMP,
    time_assign_care TIMESTAMP,
    time_assign_marketer TIMESTAMP,
    time_send_partner TIMESTAMP,
    
    -- Ghi chú
    note TEXT,
    note_print TEXT,
    note_image TEXT[],
    
    -- JSON columns cho nested objects (PostgreSQL JSONB)
    activated_combo_products JSONB,
    activated_promotion_advances JSONB,
    additional_info JSONB,
    advanced_platform_fee JSONB,
    assigning_care JSONB,
    assigning_seller JSONB,
    bank_payments JSONB,
    bank_transfer_images TEXT[],
    call_laters JSONB,
    creator JSONB,
    customer JSONB,
    customer_referral_code JSONB,
    free_products_priced_between_approx JSONB,
    histories JSONB,
    invoice_info_list JSONB,
    items JSONB,
    last_editor JSONB,
    marketer JSONB,
    partner JSONB,
    payment_purchase_histories JSONB,
    prepaid_by_point JSONB,
    reports_by_phone JSONB,
    reward_points_for_old_customers JSONB,
    shipping_address JSONB,
    status_history JSONB,
    tags JSONB,
    viewing JSONB,
    warehouse_info JSONB,
    einvoices JSONB,
    order_returned_ids TEXT,
    
    -- Sync metadata
    synced_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Indexes cho orders
CREATE INDEX IF NOT EXISTS idx_orders_pancake_id ON orders(pancake_id);
CREATE INDEX IF NOT EXISTS idx_orders_customer_id ON orders(customer_id);
CREATE INDEX IF NOT EXISTS idx_orders_status ON orders(status);
CREATE INDEX IF NOT EXISTS idx_orders_updated_at ON orders(updated_at);
CREATE INDEX IF NOT EXISTS idx_orders_inserted_at ON orders(inserted_at);
CREATE INDEX IF NOT EXISTS idx_orders_shop_id ON orders(shop_id);

-- =============================================
-- Bảng: customers (Khách hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS customers (
    id BIGSERIAL PRIMARY KEY,
    pancake_id TEXT UNIQUE NOT NULL,
    
    customer_id TEXT,
    shop_customer_id UUID,
    
    -- Thông tin cơ bản
    name TEXT,
    fb_id TEXT,
    gender VARCHAR(50),
    date_of_birth DATE,
    
    -- Liên hệ
    phone_numbers TEXT[],
    emails TEXT[],
    conversation_link TEXT,
    
    -- Thông tin khác
    assigned_user_id TEXT,
    level_id TEXT,
    referral_code TEXT,
    reward_point NUMERIC(18, 2),
    
    is_block BOOLEAN DEFAULT FALSE,
    is_discount_by_level BOOLEAN DEFAULT FALSE,
    
    -- Thống kê
    order_count INTEGER DEFAULT 0,
    succeed_order_count INTEGER DEFAULT 0,
    purchased_amount BIGINT DEFAULT 0,
    last_order_at TIMESTAMP,
    
    -- JSON columns
    notes JSONB,
    shop_customer_address JSONB,
    tags TEXT[],
    
    -- Sync metadata
    synced_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_customers_pancake_id ON customers(pancake_id);
CREATE INDEX IF NOT EXISTS idx_customers_customer_id ON customers(customer_id);
CREATE INDEX IF NOT EXISTS idx_customers_fb_id ON customers(fb_id);
CREATE INDEX IF NOT EXISTS idx_customers_last_order_at ON customers(last_order_at);

-- =============================================
-- Bảng: products (Sản phẩm)
-- =============================================
CREATE TABLE IF NOT EXISTS products (
    id BIGSERIAL PRIMARY KEY,
    pancake_id BIGINT UNIQUE NOT NULL,
    
    name VARCHAR(255),
    sku VARCHAR(100),
    price NUMERIC(18, 2),
    status VARCHAR(50),
    
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    
    -- Sync metadata
    synced_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_products_pancake_id ON products(pancake_id);

-- =============================================
-- Bảng: sync_logs (Log quá trình sync)
-- =============================================
CREATE TABLE IF NOT EXISTS sync_logs (
    id BIGSERIAL PRIMARY KEY,
    sync_name VARCHAR(100) NOT NULL,
    last_sync_time TIMESTAMP,
    status VARCHAR(50) NOT NULL,
    records_synced INTEGER DEFAULT 0,
    error_message TEXT,
    started_at TIMESTAMP NOT NULL,
    completed_at TIMESTAMP,
    duration_seconds INTEGER
);

CREATE INDEX IF NOT EXISTS idx_sync_logs_sync_name ON sync_logs(sync_name);
CREATE INDEX IF NOT EXISTS idx_sync_logs_started_at ON sync_logs(started_at);

-- =============================================
-- Comments
-- =============================================
COMMENT ON TABLE orders IS 'Bảng lưu thông tin đơn hàng từ Pancake POS';
COMMENT ON TABLE customers IS 'Bảng lưu thông tin khách hàng từ Pancake POS';
COMMENT ON TABLE products IS 'Bảng lưu thông tin sản phẩm từ Pancake POS';
COMMENT ON TABLE sync_logs IS 'Bảng log quá trình đồng bộ dữ liệu';

