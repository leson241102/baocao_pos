-- Thêm cột combo_type vào bảng combo
-- combo_type: 'LT' hoặc 'LT_1_2'
-- 'LT': Combo để tính LT1, LT2, LT3, LT4
-- 'LT_1_2': Combo để tính LT 1/2 (tổng LT1 + LT2)

ALTER TABLE combo
ADD COLUMN IF NOT EXISTS combo_type VARCHAR(10) NULL DEFAULT 'LT' COMMENT 'Loại combo: LT hoặc LT_1_2';

-- Cập nhật các combo hiện tại thành 'LT' (mặc định)
UPDATE combo
SET combo_type = 'LT'
WHERE combo_type IS NULL;

-- Tạo index để tối ưu query
CREATE INDEX IF NOT EXISTS idx_combo_combo_type ON combo(combo_type);

