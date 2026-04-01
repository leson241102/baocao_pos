CREATE TABLE IF NOT EXISTS product_substitutions_backup AS 
SELECT * FROM product_substitutions;
ALTER TABLE product_substitutions 
  DROP COLUMN IF EXISTS source_product_id,
  DROP COLUMN IF EXISTS source_variation_id,
  DROP COLUMN IF EXISTS source_quantity,
  DROP COLUMN IF EXISTS target_product_id,
  DROP COLUMN IF EXISTS target_variation_id,
  DROP COLUMN IF EXISTS target_quantity;
ALTER TABLE product_substitutions 
  ADD COLUMN group_id BIGINT NOT NULL DEFAULT 0 COMMENT 'ID nhÃ³m thuá»‘c thay tháº¿ (tá»± Ä‘á»™ng táº¡o)',
  ADD COLUMN group_name VARCHAR(255) NOT NULL DEFAULT '' COMMENT 'TÃªn nhÃ³m thuá»‘c thay tháº¿',
  ADD COLUMN product_id VARCHAR(64) NOT NULL DEFAULT '' COMMENT 'ID sáº£n pháº©m trong nhÃ³m',
  ADD COLUMN variation_id VARCHAR(64) NULL COMMENT 'ID biáº¿n thá»ƒ (cÃ³ thá»ƒ NULL)',
  ADD COLUMN quantity INT NOT NULL DEFAULT 1 COMMENT 'Sá»‘ lÆ°á»£ng quy Ä‘á»•i (máº·c Ä‘á»‹nh 1)';
DROP INDEX IF EXISTS idx_source_product ON product_substitutions;
DROP INDEX IF EXISTS idx_target_product ON product_substitutions;
DROP INDEX IF EXISTS idx_source_target ON product_substitutions;
CREATE INDEX idx_group_id ON product_substitutions (group_id);
CREATE INDEX idx_group_name ON product_substitutions (group_name);
CREATE INDEX idx_product ON product_substitutions (product_id, variation_id);
CREATE INDEX idx_group_product ON product_substitutions (group_id, product_id, variation_id);
