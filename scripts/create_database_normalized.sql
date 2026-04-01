-- =============================================
-- Script tạo Database và các bảng cho Pancake Sync
-- PostgreSQL - Normalized Schema (tách riêng các object)
-- Dựa trên JSON structure thực tế từ API
-- =============================================

-- =============================================
-- Bảng: customers (Khách hàng) - Tạo trước để orders có thể tham chiếu
-- =============================================
CREATE TABLE IF NOT EXISTS customers (
    id BIGSERIAL PRIMARY KEY,
    pancake_id TEXT UNIQUE NOT NULL,
    
    -- Thông tin cơ bản
    customer_id TEXT,
    shop_customer_id UUID,
    name TEXT,
    username TEXT,
    fb_id TEXT,
    gender VARCHAR(50),
    date_of_birth DATE,
    
    -- Liên hệ
    phone_numbers TEXT[],
    emails TEXT[],
    conversation_link TEXT,
    
    -- Thông tin khác
    assigned_user_id TEXT,
    creator_id TEXT,
    user_block_id TEXT,
    level TEXT,
    referral_code TEXT,
    reward_point NUMERIC(18, 2),
    used_reward_point NUMERIC(18, 2),
    current_debts NUMERIC(18, 2),
    currency TEXT,
    
    -- Flags
    is_block BOOLEAN DEFAULT FALSE,
    is_discount_by_level BOOLEAN DEFAULT FALSE,
    is_adjust_debts BOOLEAN,
    active_levera_pay BOOLEAN DEFAULT FALSE,
    
    -- Thống kê
    order_count INTEGER DEFAULT 0,
    succeed_order_count INTEGER DEFAULT 0,
    returned_order_count INTEGER DEFAULT 0,
    purchased_amount NUMERIC(18, 2) DEFAULT 0,
    count_referrals INTEGER DEFAULT 0,
    total_amount_referred NUMERIC(18, 2),
    last_order_at TIMESTAMP,
    
    -- Order sources
    order_sources TEXT[],
    
    -- Timestamps
    inserted_at TIMESTAMP,
    updated_at TIMESTAMP,
    
    -- Sync metadata
    synced_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_customers_pancake_id ON customers(pancake_id);
CREATE INDEX IF NOT EXISTS idx_customers_customer_id ON customers(customer_id);
CREATE INDEX IF NOT EXISTS idx_customers_fb_id ON customers(fb_id);
CREATE INDEX IF NOT EXISTS idx_customers_shop_customer_id ON customers(shop_customer_id);

-- =============================================
-- Bảng: customer_addresses (Địa chỉ khách hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS customer_addresses (
    id BIGSERIAL PRIMARY KEY,
    customer_id BIGINT NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    pancake_address_id TEXT,
    
    address TEXT,
    full_address TEXT,
    full_name TEXT,
    phone_number TEXT,
    country_code INTEGER,
    province_id TEXT,
    district_id TEXT,
    commune_id TEXT,
    post_code TEXT,
    
    CONSTRAINT fk_customer_addresses_customer FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_customer_addresses_customer_id ON customer_addresses(customer_id);

-- =============================================
-- Bảng: customer_notes (Ghi chú khách hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS customer_notes (
    id BIGSERIAL PRIMARY KEY,
    customer_id BIGINT NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    pancake_note_id TEXT,
    
    message TEXT,
    order_id TEXT,
    created_at BIGINT,
    updated_at BIGINT,
    removed_at BIGINT,
    
    -- JSON columns
    created_by JSONB,
    edit_history JSONB,
    images TEXT[],
    links TEXT[],
    
    CONSTRAINT fk_customer_notes_customer FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_customer_notes_customer_id ON customer_notes(customer_id);

-- =============================================
-- Bảng: customer_tags (Thẻ khách hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS customer_tags (
    id BIGSERIAL PRIMARY KEY,
    customer_id BIGINT NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    
    tag_id TEXT,
    tag_name TEXT,
    tag_data JSONB,
    
    CONSTRAINT fk_customer_tags_customer FOREIGN KEY (customer_id) REFERENCES customers(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_customer_tags_customer_id ON customer_tags(customer_id);

-- =============================================
-- Bảng: products (Sản phẩm) - Tạo trước để order_items có thể tham chiếu
-- =============================================
CREATE TABLE IF NOT EXISTS products (
    id BIGSERIAL PRIMARY KEY,
    pancake_id TEXT UNIQUE NOT NULL,
    
    name TEXT,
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
-- Bảng: pages (Trang Facebook)
-- =============================================
CREATE TABLE IF NOT EXISTS pages (
    id BIGSERIAL PRIMARY KEY,
    pancake_page_id TEXT UNIQUE NOT NULL,
    
    name TEXT,
    username TEXT,
    
    synced_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_pages_pancake_page_id ON pages(pancake_page_id);

-- =============================================
-- Bảng: orders (Đơn hàng chính)
-- =============================================
CREATE TABLE IF NOT EXISTS orders (
    id BIGSERIAL PRIMARY KEY,
    pancake_id TEXT UNIQUE NOT NULL,
    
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
    status_name TEXT,
    sub_status INTEGER,
    is_locked BOOLEAN DEFAULT FALSE,
    is_free_shipping BOOLEAN DEFAULT FALSE,
    is_from_ecommerce BOOLEAN DEFAULT FALSE,
    is_linked_partner BOOLEAN DEFAULT FALSE,
    is_live_shopping BOOLEAN DEFAULT FALSE,
    is_livestream BOOLEAN DEFAULT FALSE,
    is_smc BOOLEAN DEFAULT FALSE,
    is_exchange_order BOOLEAN DEFAULT FALSE,
    received_at_shop BOOLEAN DEFAULT FALSE,
    
    -- Thông tin khách hàng (ID references)
    customer_id TEXT,
    shop_customer_id UUID,
    shop_customer_address_id TEXT,
    duplicated_customer BOOLEAN DEFAULT FALSE,
    duplicated_phone BOOLEAN DEFAULT FALSE,
    
    -- Thông tin người tạo/chỉnh sửa (ID references)
    creator_id TEXT,
    last_editor_id TEXT,
    assigning_care_id TEXT,
    assigning_seller_id TEXT,
    lock_order_by_user TEXT,
    
    -- Thông tin marketer (ID references)
    marketer_id TEXT,
    pke_mkter TEXT,
    post_id TEXT,
    page_id TEXT,
    order_sources TEXT,
    order_sources_name TEXT,
    ads_source TEXT,
    ad_id TEXT,
    
    -- Thông tin vận chuyển (ID references)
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
    exchange_payment BIGINT,
    levera_point BIGINT,
    
    -- Giá trị đơn hàng
    total_price BIGINT,
    total_price_after_sub_discount BIGINT,
    total_discount BIGINT,
    discount BIGINT,
    discount_by_customer_level BIGINT,
    tax BIGINT,
    fee_marketplace BIGINT,
    total_quantity INTEGER,
    items_length INTEGER,
    prepaid BIGINT,
    buyer_total_amount BIGINT,
    return_fee BIGINT,
    exchange_value BIGINT,
    
    -- Thông tin khác
    conversation_id TEXT,
    warehouse_id TEXT,
    shop_id INTEGER,
    shop_partner_id INTEGER,
    marketplace_id TEXT,
    printing_count INTEGER DEFAULT 0,
    returned_reason INTEGER,
    returned_reason_name TEXT,
    order_returned_ids TEXT,
    link TEXT,
    order_link TEXT,
    
    -- Shopify fields
    shopify_order_id TEXT,
    shopify_draft_order_id TEXT,
    shopify_abandon_checkout_id INTEGER,
    
    -- UTM tracking
    p_utm_source TEXT,
    p_utm_medium TEXT,
    p_utm_campaign TEXT,
    p_utm_content TEXT,
    p_utm_term TEXT,
    p_utm_id TEXT,
    
    -- Customer referral
    customer_referral_code TEXT,
    
    -- Bill info
    bill_full_name TEXT,
    bill_phone_number TEXT,
    bill_email TEXT,
    
    -- Thời gian
    inserted_at TIMESTAMP,
    updated_at TIMESTAMP,
    last_update_status_at TIMESTAMP,
    estimate_delivery_date TIMESTAMP,
    paid_at TIMESTAMP,
    picked_up_at TIMESTAMP,
    time_assign_care TIMESTAMP,
    time_assign_seller TIMESTAMP,
    time_assign_marketer TIMESTAMP,
    time_send_partner TIMESTAMP,
    
    -- Ghi chú
    note TEXT,
    note_print TEXT,
    note_image TEXT[],
    bank_transfer_images TEXT[],
    customer_needs TEXT[],
    
    -- Botcake
    botcake_info JSONB,
    
    -- Sync metadata
    synced_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_orders_pancake_id ON orders(pancake_id);
CREATE INDEX IF NOT EXISTS idx_orders_customer_id ON orders(customer_id);
CREATE INDEX IF NOT EXISTS idx_orders_status ON orders(status);
CREATE INDEX IF NOT EXISTS idx_orders_updated_at ON orders(updated_at);
CREATE INDEX IF NOT EXISTS idx_orders_inserted_at ON orders(inserted_at);
CREATE INDEX IF NOT EXISTS idx_orders_shop_id ON orders(shop_id);

-- =============================================
-- Bảng: order_items (Chi tiết sản phẩm trong đơn)
-- =============================================
CREATE TABLE IF NOT EXISTS order_items (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    pancake_item_id TEXT,
    
    product_id TEXT,
    variation_id TEXT,
    quantity INTEGER,
    added_to_cart_quantity INTEGER,
    returned_count INTEGER,
    return_quantity INTEGER,
    returning_quantity INTEGER,
    exchange_count INTEGER,
    
    discount_each_product BIGINT,
    same_price_discount BIGINT,
    total_discount BIGINT,
    
    is_bonus_product BOOLEAN DEFAULT FALSE,
    is_composite BOOLEAN DEFAULT FALSE,
    is_discount_percent BOOLEAN DEFAULT FALSE,
    is_wholesale BOOLEAN DEFAULT FALSE,
    one_time_product BOOLEAN DEFAULT FALSE,
    
    measure_group_id BIGINT,
    composite_item_id TEXT,
    note TEXT,
    note_product TEXT,
    assigning_seller_id TEXT,
    
    inserted_at TIMESTAMP,
    
    -- JSON columns cho nested objects trong item
    components JSONB,
    variation_info JSONB,
    quantity_by_combo_products JSONB,
    
    CONSTRAINT fk_order_items_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_items_order_id ON order_items(order_id);
CREATE INDEX IF NOT EXISTS idx_order_items_product_id ON order_items(product_id);
CREATE INDEX IF NOT EXISTS idx_order_items_pancake_item_id ON order_items(pancake_item_id);

-- =============================================
-- Bảng: order_shipping_addresses (Địa chỉ giao hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS order_shipping_addresses (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    -- Địa chỉ
    address TEXT,
    full_address TEXT,
    new_full_address TEXT,
    
    -- Địa chỉ chi tiết
    country_code TEXT,
    province_id TEXT,
    province_name TEXT,
    new_province_id TEXT,
    district_id TEXT,
    district_name TEXT,
    commune_id TEXT,
    commune_name TEXT,
    commnue_name TEXT,
    post_code TEXT,
    commune_code_sicepat TEXT,
    
    -- Thông tin người nhận
    full_name TEXT,
    phone_number TEXT,
    
    -- Marketplace
    marketplace_address JSONB,
    
    render_type TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    additional_data JSONB,
    
    CONSTRAINT fk_order_shipping_addresses_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_shipping_addresses_order_id ON order_shipping_addresses(order_id);

-- =============================================
-- Bảng: order_warehouses (Thông tin kho)
-- =============================================
CREATE TABLE IF NOT EXISTS order_warehouses (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    warehouse_id TEXT,
    name TEXT,
    address TEXT,
    full_address TEXT,
    phone_number TEXT,
    postcode TEXT,
    
    -- Location IDs
    province_id TEXT,
    district_id TEXT,
    commune_id TEXT,
    
    -- Other
    custom_id TEXT,
    ffm_id TEXT,
    affiliate_id TEXT,
    has_snappy_service BOOLEAN DEFAULT FALSE,
    settings JSONB,
    
    -- Dữ liệu JSON cho các trường khác
    warehouse_data JSONB,
    
    CONSTRAINT fk_order_warehouses_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_warehouses_order_id ON order_warehouses(order_id);

-- =============================================
-- Bảng: order_partners (Đơn vị vận chuyển)
-- =============================================
CREATE TABLE IF NOT EXISTS order_partners (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    partner_id INTEGER,
    partner_name TEXT,
    partner_code TEXT,
    partner_type TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    partner_data JSONB,
    
    CONSTRAINT fk_order_partners_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_partners_order_id ON order_partners(order_id);

-- =============================================
-- Bảng: order_customers (Thông tin khách hàng trong đơn)
-- =============================================
CREATE TABLE IF NOT EXISTS order_customers (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    customer_id TEXT,
    shop_customer_id UUID,
    customer_name TEXT,
    customer_phone TEXT,
    customer_email TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    customer_data JSONB,
    
    CONSTRAINT fk_order_customers_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_customers_order_id ON order_customers(order_id);
CREATE INDEX IF NOT EXISTS idx_order_customers_customer_id ON order_customers(customer_id);

-- =============================================
-- Bảng: order_creators (Người tạo đơn)
-- =============================================
CREATE TABLE IF NOT EXISTS order_creators (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    creator_id TEXT,
    creator_name TEXT,
    creator_email TEXT,
    creator_phone TEXT,
    creator_fb_id TEXT,
    creator_avatar_url TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    creator_data JSONB,
    
    CONSTRAINT fk_order_creators_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_creators_order_id ON order_creators(order_id);

-- =============================================
-- Bảng: order_last_editors (Người chỉnh sửa cuối)
-- =============================================
CREATE TABLE IF NOT EXISTS order_last_editors (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    editor_id TEXT,
    editor_name TEXT,
    editor_email TEXT,
    editor_phone TEXT,
    editor_fb_id TEXT,
    editor_avatar_url TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    editor_data JSONB,
    
    CONSTRAINT fk_order_last_editors_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_last_editors_order_id ON order_last_editors(order_id);

-- =============================================
-- Bảng: order_marketers (Marketer)
-- =============================================
CREATE TABLE IF NOT EXISTS order_marketers (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    marketer_id TEXT,
    marketer_name TEXT,
    marketer_email TEXT,
    marketer_phone TEXT,
    marketer_fb_id TEXT,
    marketer_avatar_url TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    marketer_data JSONB,
    
    CONSTRAINT fk_order_marketers_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_marketers_order_id ON order_marketers(order_id);

-- =============================================
-- Bảng: order_assigning_cares (Người chăm sóc)
-- =============================================
CREATE TABLE IF NOT EXISTS order_assigning_cares (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    care_id TEXT,
    care_name TEXT,
    care_email TEXT,
    care_phone TEXT,
    care_fb_id TEXT,
    care_avatar_url TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    care_data JSONB,
    
    CONSTRAINT fk_order_assigning_cares_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_assigning_cares_order_id ON order_assigning_cares(order_id);

-- =============================================
-- Bảng: order_assigning_sellers (Người bán)
-- =============================================
CREATE TABLE IF NOT EXISTS order_assigning_sellers (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    seller_id TEXT,
    seller_name TEXT,
    seller_email TEXT,
    seller_phone TEXT,
    seller_fb_id TEXT,
    seller_avatar_url TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    seller_data JSONB,
    
    CONSTRAINT fk_order_assigning_sellers_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_assigning_sellers_order_id ON order_assigning_sellers(order_id);

-- =============================================
-- Bảng: order_histories (Lịch sử đơn hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS order_histories (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    editor_id TEXT,
    updated_at TIMESTAMP,
    
    -- Dữ liệu JSON cho toàn bộ history object
    history_data JSONB,
    
    CONSTRAINT fk_order_histories_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_histories_order_id ON order_histories(order_id);
CREATE INDEX IF NOT EXISTS idx_order_histories_updated_at ON order_histories(updated_at);

-- =============================================
-- Bảng: order_status_histories (Lịch sử trạng thái)
-- =============================================
CREATE TABLE IF NOT EXISTS order_status_histories (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    status INTEGER,
    old_status INTEGER,
    status_name TEXT,
    sub_status INTEGER,
    updated_at TIMESTAMP,
    editor_id TEXT,
    editor_name TEXT,
    editor_fb TEXT,
    editor_avatar_url TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    status_data JSONB,
    
    CONSTRAINT fk_order_status_histories_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_status_histories_order_id ON order_status_histories(order_id);
CREATE INDEX IF NOT EXISTS idx_order_status_histories_changed_at ON order_status_histories(updated_at);

-- =============================================
-- Bảng: order_tags (Thẻ đơn hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS order_tags (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    tag_id TEXT,
    tag_name TEXT,
    tag_color TEXT,
    tag_type TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    tag_data JSONB,
    
    CONSTRAINT fk_order_tags_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_tags_order_id ON order_tags(order_id);

-- =============================================
-- Bảng: order_activated_combo_products (Combo sản phẩm)
-- =============================================
CREATE TABLE IF NOT EXISTS order_activated_combo_products (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    combo_id TEXT,
    combo_name TEXT,
    combo_code TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    combo_data JSONB,
    
    CONSTRAINT fk_order_activated_combo_products_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_activated_combo_products_order_id ON order_activated_combo_products(order_id);

-- =============================================
-- Bảng: order_activated_promotion_advances (Khuyến mãi)
-- =============================================
CREATE TABLE IF NOT EXISTS order_activated_promotion_advances (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    promotion_id TEXT,
    promotion_name TEXT,
    promotion_code TEXT,
    discount_amount BIGINT,
    discount_percent NUMERIC(5,2),
    
    -- Dữ liệu JSON cho các trường khác
    promotion_data JSONB,
    
    CONSTRAINT fk_order_activated_promotion_advances_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_activated_promotion_advances_order_id ON order_activated_promotion_advances(order_id);

-- =============================================
-- Bảng: order_additional_infos (Thông tin bổ sung)
-- =============================================
CREATE TABLE IF NOT EXISTS order_additional_infos (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    info_key TEXT,
    info_value TEXT,
    info_type TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    info_data JSONB,
    
    CONSTRAINT fk_order_additional_infos_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_additional_infos_order_id ON order_additional_infos(order_id);

-- =============================================
-- Bảng: order_advanced_platform_fees (Phí nền tảng)
-- =============================================
CREATE TABLE IF NOT EXISTS order_advanced_platform_fees (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    fee_type TEXT,
    fee_amount BIGINT,
    fee_percent NUMERIC(5,2),
    fee_description TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    fee_data JSONB,
    
    CONSTRAINT fk_order_advanced_platform_fees_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_advanced_platform_fees_order_id ON order_advanced_platform_fees(order_id);

-- =============================================
-- Bảng: order_bank_payments (Thanh toán ngân hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS order_bank_payments (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    bank_name TEXT,
    bank_account TEXT,
    bank_account_name TEXT,
    payment_amount BIGINT,
    payment_date TIMESTAMP,
    transaction_code TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    payment_data JSONB,
    
    CONSTRAINT fk_order_bank_payments_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_bank_payments_order_id ON order_bank_payments(order_id);

-- =============================================
-- Bảng: order_prepaid_by_points (Thanh toán bằng điểm)
-- =============================================
CREATE TABLE IF NOT EXISTS order_prepaid_by_points (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    points_used INTEGER,
    points_value BIGINT,
    money NUMERIC(18, 2),
    point INTEGER,
    points_rate NUMERIC(10,2),
    
    -- Dữ liệu JSON cho các trường khác
    points_data JSONB,
    
    CONSTRAINT fk_order_prepaid_by_points_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_prepaid_by_points_order_id ON order_prepaid_by_points(order_id);

-- =============================================
-- Bảng: order_payment_purchase_histories (Lịch sử thanh toán)
-- =============================================
CREATE TABLE IF NOT EXISTS order_payment_purchase_histories (
    id BIGSERIAL PRIMARY KEY,
    order_id BIGINT NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    payment_type TEXT,
    payment_method TEXT,
    payment_amount BIGINT,
    payment_date TIMESTAMP,
    transaction_id TEXT,
    status TEXT,
    
    -- Dữ liệu JSON cho các trường khác
    payment_data JSONB,
    
    CONSTRAINT fk_order_payment_purchase_histories_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_order_payment_purchase_histories_order_id ON order_payment_purchase_histories(order_id);
CREATE INDEX IF NOT EXISTS idx_order_payment_purchase_histories_payment_date ON order_payment_purchase_histories(payment_date);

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
-- Foreign Keys (tạo sau khi tất cả bảng đã được tạo)
-- =============================================

-- Foreign key từ orders đến customers (dùng pancake_id thay vì id)
ALTER TABLE orders 
    ADD CONSTRAINT fk_orders_customer FOREIGN KEY (customer_id) 
    REFERENCES customers(pancake_id) ON DELETE SET NULL;

-- Lưu ý: page_id trong orders chỉ là string reference
-- Một số đơn hàng từ Zalo sẽ có page_id = NULL (đúng)
-- Nếu cần link với pages, có thể query bằng page_id = pages.pancake_page_id
-- Foreign key constraint tạm thời bị xóa để tránh lỗi khi sync

-- Foreign key từ order_items đến products (dùng pancake_id)
ALTER TABLE order_items 
    ADD CONSTRAINT fk_order_items_product FOREIGN KEY (product_id) 
    REFERENCES products(pancake_id) ON DELETE SET NULL;

-- =============================================
-- Comments
-- =============================================
COMMENT ON TABLE orders IS 'Bảng lưu thông tin đơn hàng từ Pancake POS';
COMMENT ON TABLE order_items IS 'Bảng lưu chi tiết sản phẩm trong đơn hàng';
COMMENT ON TABLE order_shipping_addresses IS 'Bảng lưu địa chỉ giao hàng';
COMMENT ON TABLE order_partners IS 'Bảng lưu thông tin đơn vị vận chuyển';
COMMENT ON TABLE order_customers IS 'Bảng lưu thông tin khách hàng trong đơn';
COMMENT ON TABLE customers IS 'Bảng lưu thông tin khách hàng từ Pancake POS';
COMMENT ON TABLE products IS 'Bảng lưu thông tin sản phẩm từ Pancake POS';
COMMENT ON TABLE sync_logs IS 'Bảng log quá trình đồng bộ dữ liệu';
