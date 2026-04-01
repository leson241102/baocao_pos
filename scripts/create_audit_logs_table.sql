-- =============================================
-- Script tạo bảng audit_logs để lưu log truy cập
-- MariaDB Schema
-- =============================================

DROP TABLE IF EXISTS `audit_logs`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!40101 SET character_set_client = utf8mb4 */;
CREATE TABLE `audit_logs` (
  `id` BIGINT(20) UNSIGNED NOT NULL AUTO_INCREMENT,
  `user_id` VARCHAR(64) DEFAULT NULL COMMENT 'ID người dùng (nếu có)',
  `user_name` VARCHAR(255) DEFAULT NULL COMMENT 'Tên người dùng (nếu có)',
  `action` VARCHAR(100) NOT NULL COMMENT 'Hành động: VIEW_REPORT, SAVE_COMBO, EXPORT_EXCEL, etc.',
  `resource` VARCHAR(255) DEFAULT NULL COMMENT 'Tài nguyên: API endpoint, page name',
  `ip_address` VARCHAR(45) DEFAULT NULL COMMENT 'Địa chỉ IP',
  `user_agent` VARCHAR(512) DEFAULT NULL COMMENT 'User Agent của browser',
  `request_method` VARCHAR(10) DEFAULT NULL COMMENT 'HTTP Method: GET, POST, PUT, DELETE',
  `request_path` VARCHAR(512) DEFAULT NULL COMMENT 'Đường dẫn request',
  `status_code` INT(11) DEFAULT NULL COMMENT 'HTTP Status Code',
  `status` VARCHAR(50) NOT NULL DEFAULT 'SUCCESS' COMMENT 'Trạng thái: SUCCESS, FAILED, ERROR',
  `error_message` TEXT DEFAULT NULL COMMENT 'Thông báo lỗi (nếu có)',
  `details` TEXT DEFAULT NULL COMMENT 'Chi tiết bổ sung (JSON hoặc text)',
  `created_at` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT 'Thời gian tạo',
  PRIMARY KEY (`id`),
  KEY `idx_action` (`action`),
  KEY `idx_user_id` (`user_id`),
  KEY `idx_created_at` (`created_at`),
  KEY `idx_status` (`status`),
  KEY `idx_resource` (`resource`),
  KEY `idx_ip_address` (`ip_address`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci COMMENT='Bảng lưu audit log các thao tác của người dùng';
/*!40101 SET character_set_client = @saved_cs_client */;

