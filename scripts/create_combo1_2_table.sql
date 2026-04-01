-- =============================================
-- Script tạo bảng combo1_2 cho cấu hình LT 1/2
-- MariaDB
-- =============================================

/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE IF NOT EXISTS `combo1_2` (
  `id` BIGINT(20) UNSIGNED NOT NULL AUTO_INCREMENT,
  `combo_name` VARCHAR(255) NOT NULL COMMENT 'Tên combo',
  `product_id` VARCHAR(64) DEFAULT NULL COMMENT 'ID sản phẩm',
  `variation_id` VARCHAR(64) DEFAULT NULL COMMENT 'ID variation (nếu có)',
  `product_name` VARCHAR(512) NOT NULL COMMENT 'Tên sản phẩm',
  `unit_price` DECIMAL(18,4) NOT NULL DEFAULT 0.0000 COMMENT 'Giá đơn vị',
  `quantity` INT(11) NOT NULL DEFAULT 1 COMMENT 'Số lượng',
  `amount` DECIMAL(18,4) NOT NULL DEFAULT 0.0000 COMMENT 'Thành tiền (unit_price * quantity)',
  `combo_price` DECIMAL(18,4) NOT NULL DEFAULT 0.0000 COMMENT 'Giá combo (tổng của tất cả thành tiền trong combo)',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Thời gian tạo',
  `updated_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP COMMENT 'Thời gian cập nhật',
  PRIMARY KEY (`id`),
  KEY `idx_combo1_2_name` (`combo_name`),
  KEY `idx_combo1_2_product_id` (`product_id`),
  KEY `idx_combo1_2_variation_id` (`variation_id`),
  CONSTRAINT `fk_combo1_2_product` FOREIGN KEY (`product_id`) REFERENCES `products` (`id`) ON DELETE SET NULL,
  CONSTRAINT `fk_combo1_2_variation` FOREIGN KEY (`variation_id`) REFERENCES `product_variations` (`id`) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Bảng lưu cấu hình combo LT 1/2';
/*!40101 SET character_set_client = @saved_cs_client */;

