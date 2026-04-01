-- =============================================
-- Script tạo Database mới - Schema đơn giản và tập trung
-- PostgreSQL
-- =============================================

-- =============================================
-- Bảng: users (Nhân viên)
-- =============================================
CREATE TABLE IF NOT EXISTS users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    pancake_user_id VARCHAR(100) UNIQUE,
    full_name VARCHAR(150),
    email VARCHAR(150),
    role VARCHAR(50),  -- admin, sale, cskh
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_users_pancake_user_id ON users(pancake_user_id);
CREATE INDEX IF NOT EXISTS idx_users_email ON users(email);

-- =============================================
-- Bảng: channels (Kênh bán)
-- =============================================
CREATE TABLE IF NOT EXISTS channels (
    id SERIAL PRIMARY KEY,
    code VARCHAR(50) UNIQUE NOT NULL,  -- FB, IG, WEB, ZALO
    name VARCHAR(100) NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_channels_code ON channels(code);

-- Insert default channels
INSERT INTO channels (code, name) VALUES 
    ('FB', 'Facebook'),
    ('IG', 'Instagram'),
    ('WEB', 'Website'),
    ('ZALO', 'Zalo')
ON CONFLICT (code) DO NOTHING;

-- =============================================
-- Bảng: pages (Fanpage / Shop)
-- =============================================
CREATE TABLE IF NOT EXISTS pages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    pancake_page_id VARCHAR(100) UNIQUE NOT NULL,
    name VARCHAR(150),
    channel_id INT REFERENCES channels(id) ON DELETE SET NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_pages_pancake_page_id ON pages(pancake_page_id);
CREATE INDEX IF NOT EXISTS idx_pages_channel_id ON pages(channel_id);

-- =============================================
-- Bảng: customers (Khách hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS customers (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    pancake_cus_id VARCHAR(100) UNIQUE,
    full_name VARCHAR(150),
    phone VARCHAR(20),
    email VARCHAR(150),
    facebook_id VARCHAR(100),
    address VARCHAR(255),
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_customers_pancake_cus_id ON customers(pancake_cus_id);
CREATE INDEX IF NOT EXISTS idx_customers_phone ON customers(phone);
CREATE INDEX IF NOT EXISTS idx_customers_facebook_id ON customers(facebook_id);

-- =============================================
-- Bảng: products (Sản phẩm)
-- =============================================
CREATE TABLE IF NOT EXISTS products (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    pancake_product_id VARCHAR(100) UNIQUE,
    sku VARCHAR(50),
    name VARCHAR(255),
    price DECIMAL(18,2),
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_products_pancake_product_id ON products(pancake_product_id);
CREATE INDEX IF NOT EXISTS idx_products_sku ON products(sku);

-- =============================================
-- Bảng: orders (Đơn hàng - TRUNG TÂM)
-- =============================================
CREATE TABLE IF NOT EXISTS orders (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    pancake_order_id VARCHAR(100) UNIQUE NOT NULL,
    
    -- Foreign Keys
    customer_id UUID REFERENCES customers(id) ON DELETE SET NULL,
    user_id UUID REFERENCES users(id) ON DELETE SET NULL,
    page_id UUID REFERENCES pages(id) ON DELETE SET NULL,
    channel_id INT REFERENCES channels(id) ON DELETE SET NULL,
    
    -- Thông tin đơn hàng
    order_code VARCHAR(50),
    status VARCHAR(50),
    total_amount DECIMAL(18,2),
    shipping_fee DECIMAL(18,2),
    discount DECIMAL(18,2),
    cod_amount DECIMAL(18,2),
    money_to_collect DECIMAL(18,2),
    
    -- Timestamps
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_orders_pancake_order_id ON orders(pancake_order_id);
CREATE INDEX IF NOT EXISTS idx_orders_customer_id ON orders(customer_id);
CREATE INDEX IF NOT EXISTS idx_orders_user_id ON orders(user_id);
CREATE INDEX IF NOT EXISTS idx_orders_page_id ON orders(page_id);
CREATE INDEX IF NOT EXISTS idx_orders_channel_id ON orders(channel_id);
CREATE INDEX IF NOT EXISTS idx_orders_status ON orders(status);
CREATE INDEX IF NOT EXISTS idx_orders_created_at ON orders(created_at);

-- =============================================
-- Bảng: order_items (Chi tiết đơn hàng)
-- =============================================
CREATE TABLE IF NOT EXISTS order_items (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id UUID NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    product_id UUID REFERENCES products(id) ON DELETE SET NULL,
    
    quantity INT,
    price DECIMAL(18,2),
    total DECIMAL(18,2),
    
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_order_items_order_id ON order_items(order_id);
CREATE INDEX IF NOT EXISTS idx_order_items_product_id ON order_items(product_id);

-- =============================================
-- Bảng: payments (Thanh toán)
-- =============================================
CREATE TABLE IF NOT EXISTS payments (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id UUID NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    method VARCHAR(50),  -- cash, bank_transfer, cod, momo, vnpay, etc.
    amount DECIMAL(18,2),
    paid_at TIMESTAMP,
    
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_payments_order_id ON payments(order_id);
CREATE INDEX IF NOT EXISTS idx_payments_method ON payments(method);

-- =============================================
-- Bảng: shipping (Vận chuyển)
-- =============================================
CREATE TABLE IF NOT EXISTS shipping (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id UUID UNIQUE NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    carrier VARCHAR(100),  -- GHN, GHTK, VNPost, Snappy, etc.
    tracking_code VARCHAR(100),
    receiver_name VARCHAR(150),
    receiver_phone VARCHAR(20),
    receiver_address VARCHAR(255),
    
    shipping_status VARCHAR(50),  -- pending, shipping, delivered, returned
    shipped_at TIMESTAMP,
    delivered_at TIMESTAMP,
    
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_shipping_order_id ON shipping(order_id);
CREATE INDEX IF NOT EXISTS idx_shipping_tracking_code ON shipping(tracking_code);
CREATE INDEX IF NOT EXISTS idx_shipping_status ON shipping(shipping_status);

-- =============================================
-- Bảng: order_status_history (Lịch sử trạng thái)
-- =============================================
CREATE TABLE IF NOT EXISTS order_status_history (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id UUID NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    
    old_status VARCHAR(50),
    new_status VARCHAR(50),
    changed_by UUID REFERENCES users(id) ON DELETE SET NULL,
    note VARCHAR(255),
    changed_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_order_status_history_order_id ON order_status_history(order_id);
CREATE INDEX IF NOT EXISTS idx_order_status_history_changed_at ON order_status_history(changed_at);

-- =============================================
-- Bảng: conversations (Luồng chat)
-- =============================================
CREATE TABLE IF NOT EXISTS conversations (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    pancake_conversation_id VARCHAR(100) UNIQUE,
    
    customer_id UUID REFERENCES customers(id) ON DELETE SET NULL,
    page_id UUID REFERENCES pages(id) ON DELETE SET NULL,
    channel_id INT REFERENCES channels(id) ON DELETE SET NULL,
    
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_conversations_pancake_conversation_id ON conversations(pancake_conversation_id);
CREATE INDEX IF NOT EXISTS idx_conversations_customer_id ON conversations(customer_id);
CREATE INDEX IF NOT EXISTS idx_conversations_page_id ON conversations(page_id);

-- =============================================
-- Bảng: messages (Tin nhắn)
-- =============================================
CREATE TABLE IF NOT EXISTS messages (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    conversation_id UUID NOT NULL REFERENCES conversations(id) ON DELETE CASCADE,
    
    sender_type VARCHAR(20),  -- customer, staff, bot
    sender_id UUID,  -- Customers.Id hoặc Users.Id
    
    message_type VARCHAR(20),  -- text, image, sticker
    content TEXT,
    
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_messages_conversation_id ON messages(conversation_id);
CREATE INDEX IF NOT EXISTS idx_messages_created_at ON messages(created_at);

-- =============================================
-- Bảng: tags (Nhãn)
-- =============================================
CREATE TABLE IF NOT EXISTS tags (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    name VARCHAR(100) NOT NULL,
    color VARCHAR(20),
    
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_tags_name ON tags(name);

-- =============================================
-- Bảng: order_tags (N-N: Orders và Tags)
-- =============================================
CREATE TABLE IF NOT EXISTS order_tags (
    order_id UUID NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    tag_id UUID NOT NULL REFERENCES tags(id) ON DELETE CASCADE,
    
    PRIMARY KEY (order_id, tag_id)
);

CREATE INDEX IF NOT EXISTS idx_order_tags_order_id ON order_tags(order_id);
CREATE INDEX IF NOT EXISTS idx_order_tags_tag_id ON order_tags(tag_id);

-- =============================================
-- Bảng: customer_tags (N-N: Customers và Tags)
-- =============================================
CREATE TABLE IF NOT EXISTS customer_tags (
    customer_id UUID NOT NULL REFERENCES customers(id) ON DELETE CASCADE,
    tag_id UUID NOT NULL REFERENCES tags(id) ON DELETE CASCADE,
    
    PRIMARY KEY (customer_id, tag_id)
);

CREATE INDEX IF NOT EXISTS idx_customer_tags_customer_id ON customer_tags(customer_id);
CREATE INDEX IF NOT EXISTS idx_customer_tags_tag_id ON customer_tags(tag_id);

-- =============================================
-- Bảng: sync_logs (Log đồng bộ)
-- =============================================
CREATE TABLE IF NOT EXISTS sync_logs (
    id BIGSERIAL PRIMARY KEY,
    sync_name VARCHAR(100) NOT NULL,
    status VARCHAR(50) NOT NULL,
    started_at TIMESTAMP NOT NULL,
    completed_at TIMESTAMP,
    duration_seconds INT,
    records_synced INT DEFAULT 0,
    error_message TEXT,
    last_sync_time TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_sync_logs_sync_name ON sync_logs(sync_name);
CREATE INDEX IF NOT EXISTS idx_sync_logs_started_at ON sync_logs(started_at);

