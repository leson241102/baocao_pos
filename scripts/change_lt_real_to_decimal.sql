-- Thay đổi kiểu dữ liệu của customers.lt_real từ INT sang DECIMAL(10,2)
-- Để lưu được giá trị 0.5 cho combo 1/2

ALTER TABLE `customers` 
MODIFY COLUMN `lt_real` DECIMAL(10,2) NULL DEFAULT NULL COMMENT 'Số lần mua thực tế thuộc combo (LT thực tế) - có thể là 0.5 cho combo 1/2';

