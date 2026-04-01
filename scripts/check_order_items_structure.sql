-- Kiểm tra cấu trúc bảng order_items
DESCRIBE order_items;

-- Kiểm tra xem có cột id và created_at không
SELECT 
    COLUMN_NAME,
    COLUMN_TYPE,
    IS_NULLABLE,
    COLUMN_DEFAULT,
    EXTRA
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = 'order_items'
ORDER BY ORDINAL_POSITION;

