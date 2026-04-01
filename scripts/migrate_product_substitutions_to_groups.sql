-- Migration script: Chuyển đổi bảng product_substitutions sang cấu trúc nhóm thuốc thay thế
-- Cấu trúc mới: group_id + product_id (thay vì source_product_id + target_product_id)

-- Bước 1: Backup dữ liệu cũ (nếu có)
CREATE TABLE IF NOT EXISTS product_substitutions_backup AS 
SELECT * FROM product_substitutions;

-- Bước 2: Xóa dữ liệu cũ (nếu cần)
-- TRUNCATE TABLE product_substitutions;

-- Bước 3: Thay đổi cấu trúc bảng
-- Xóa các cột cũ
ALTER TABLE product_substitutions 
  DROP COLUMN IF EXISTS source_product_id,
  DROP COLUMN IF EXISTS source_variation_id,
  DROP COLUMN IF EXISTS source_quantity,
  DROP COLUMN IF EXISTS target_product_id,
  DROP COLUMN IF EXISTS target_variation_id,
  DROP COLUMN IF EXISTS target_quantity;

-- Thêm các cột mới
ALTER TABLE product_substitutions 
  ADD COLUMN group_id BIGINT NOT NULL DEFAULT 0 COMMENT 'ID nhóm thuốc thay thế (tự động tạo)',
  ADD COLUMN group_name VARCHAR(255) NOT NULL DEFAULT '' COMMENT 'Tên nhóm thuốc thay thế',
  ADD COLUMN product_id VARCHAR(64) NOT NULL DEFAULT '' COMMENT 'ID sản phẩm trong nhóm',
  ADD COLUMN variation_id VARCHAR(64) NULL COMMENT 'ID biến thể (có thể NULL)',
  ADD COLUMN quantity INT NOT NULL DEFAULT 1 COMMENT 'Số lượng quy đổi (mặc định 1)';

-- Bước 4: Xóa các index cũ
DROP INDEX IF EXISTS idx_source_product ON product_substitutions;
DROP INDEX IF EXISTS idx_target_product ON product_substitutions;
DROP INDEX IF EXISTS idx_source_target ON product_substitutions;

-- Bước 5: Thêm các index mới
CREATE INDEX idx_group_id ON product_substitutions (group_id);
CREATE INDEX idx_group_name ON product_substitutions (group_name);
CREATE INDEX idx_product ON product_substitutions (product_id, variation_id);
CREATE INDEX idx_group_product ON product_substitutions (group_id, product_id, variation_id);

-- Bước 6: Xóa default values sau khi migration xong (nếu cần)
-- ALTER TABLE product_substitutions ALTER COLUMN group_id DROP DEFAULT;
-- ALTER TABLE product_substitutions ALTER COLUMN group_name DROP DEFAULT;
-- ALTER TABLE product_substitutions ALTER COLUMN product_id DROP DEFAULT;

