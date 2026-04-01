@echo off
echo ============================================
echo Tạo bảng combo trong database MariaDB
echo ============================================
echo.

REM Kiểm tra xem mysql command có tồn tại không
where mysql >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    echo ERROR: MySQL client chưa được cài đặt hoặc chưa có trong PATH
    echo.
    echo Vui lòng:
    echo 1. Cài đặt MySQL client
    echo 2. Hoặc thêm MySQL bin folder vào PATH
    echo 3. Hoặc chạy script SQL trực tiếp trong DBeaver/MySQL Workbench
    echo.
    pause
    exit /b 1
)

echo Đang kết nối đến database...
echo Server: 100.70.133.122:3306
echo Database: pos_db
echo User: root
echo.

mysql -h 100.70.133.122 -P 3306 -u root -p123123123 pos_db < create_combo_table.sql

if %ERRORLEVEL% EQU 0 (
    echo.
    echo ============================================
    echo ✅ THÀNH CÔNG! Bảng combo đã được tạo.
    echo ============================================
) else (
    echo.
    echo ============================================
    echo ❌ LỖI! Không thể tạo bảng combo.
    echo ============================================
    echo.
    echo Vui lòng kiểm tra:
    echo - Kết nối database có đúng không?
    echo - User có quyền tạo bảng không?
    echo - Bảng combo đã tồn tại chưa?
)

echo.
pause

