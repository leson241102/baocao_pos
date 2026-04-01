@echo off
REM Script tạo database cho Pancake Sync (Windows)
REM Yêu cầu: PostgreSQL đã được cài đặt và có trong PATH

echo ============================================
echo Tạo Database cho Pancake Sync
echo ============================================
echo.

set DB_NAME=pancake_sync
set DB_USER=postgres
set DB_PASSWORD=123456
set DB_HOST=localhost
set DB_PORT=5432

echo Đang tạo database: %DB_NAME%
echo User: %DB_USER%
echo.

REM Tạo database
psql -U %DB_USER% -h %DB_HOST% -p %DB_PORT% -c "CREATE DATABASE %DB_NAME%;" 2>nul
if %ERRORLEVEL% NEQ 0 (
    echo Database có thể đã tồn tại hoặc có lỗi. Tiếp tục...
)

echo.
echo Đang tạo các bảng...
echo.

REM Chạy script SQL
psql -U %DB_USER% -h %DB_HOST% -p %DB_PORT% -d %DB_NAME% -f create_database.sql

if %ERRORLEVEL% EQU 0 (
    echo.
    echo ============================================
    echo Tạo database và bảng thành công!
    echo ============================================
) else (
    echo.
    echo ============================================
    echo Có lỗi xảy ra khi tạo database/bảng
    echo ============================================
)

pause

