-- Thêm cột lt_tay và note vào bảng customers (MariaDB)
-- lt_tay: LT người nhập (đối soát); note: ghi chú (TEXT)

SET @dbname = DATABASE();
SET @tablename = 'customers';

-- lt_tay
SET @columnname = 'lt_tay';
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = @dbname AND TABLE_NAME = @tablename AND COLUMN_NAME = @columnname
  ) > 0,
  'SELECT 1',
  CONCAT(
    'ALTER TABLE ', @tablename,
    ' ADD COLUMN ', @columnname,
    ' DECIMAL(10,2) NULL DEFAULT NULL COMMENT ''LT người nhập (đối soát)'' AFTER lt_real'
  )
));
PREPARE alterLtTay FROM @preparedStatement;
EXECUTE alterLtTay;
DEALLOCATE PREPARE alterLtTay;

-- note (TEXT)
SET @columnname = 'note';
SET @preparedStatement = (SELECT IF(
  (
    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = @dbname AND TABLE_NAME = @tablename AND COLUMN_NAME = @columnname
  ) > 0,
  'SELECT 1',
  CONCAT(
    'ALTER TABLE ', @tablename,
    ' ADD COLUMN ', @columnname,
    ' TEXT NULL COMMENT ''Ghi chú đối soát LT'' AFTER lt_tay'
  )
));
PREPARE alterNote FROM @preparedStatement;
EXECUTE alterNote;
DEALLOCATE PREPARE alterNote;
