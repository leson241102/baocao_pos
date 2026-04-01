-- Tạo bảng product_substitutions để lưu thông tin thuốc thay thế
-- Ví dụ: 1 TESTOFE PRO = 1 ERECAMAN
--        2 Duraject 60 = 1 Rilixetin

CREATE TABLE IF NOT EXISTS product_substitutions (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    
    -- Thuốc gốc (source)
    source_product_id VARCHAR(64) NOT NULL COMMENT 'ID sản phẩm gốc',
    source_variation_id VARCHAR(64) NULL COMMENT 'ID biến thể gốc (có thể NULL)',
    source_quantity INT NOT NULL DEFAULT 1 COMMENT 'Số lượng thuốc gốc',
    
    -- Thuốc thay thế (target)
    target_product_id VARCHAR(64) NOT NULL COMMENT 'ID sản phẩm thay thế',
    target_variation_id VARCHAR(64) NULL COMMENT 'ID biến thể thay thế (có thể NULL)',
    target_quantity INT NOT NULL DEFAULT 1 COMMENT 'Số lượng thuốc thay thế',
    
    -- Thời gian
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    
    -- Index để tìm kiếm nhanh
    INDEX idx_source_product (source_product_id, source_variation_id),
    INDEX idx_target_product (target_product_id, target_variation_id),
    INDEX idx_source_target (source_product_id, source_variation_id, target_product_id, target_variation_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci
COMMENT='Bảng lưu thông tin thuốc thay thế cho combo matching';

