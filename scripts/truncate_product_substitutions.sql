-- Xóa hết dữ liệu trong bảng product_substitutions
-- LƯU Ý: Câu lệnh này sẽ xóa VĨNH VIỄN tất cả dữ liệu trong bảng
-- Đảm bảo đã backup dữ liệu nếu cần thiết

TRUNCATE TABLE product_substitutions;

-- Hoặc nếu muốn xóa có điều kiện (ví dụ: chỉ xóa các record có group_id = 0):
-- DELETE FROM product_substitutions WHERE group_id = 0;

-- Hoặc xóa tất cả và reset AUTO_INCREMENT:
-- TRUNCATE TABLE product_substitutions;

