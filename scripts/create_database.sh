#!/bin/bash
# Script tạo database cho Pancake Sync (Linux/Mac)
# Yêu cầu: PostgreSQL đã được cài đặt

echo "============================================"
echo "Tạo Database cho Pancake Sync"
echo "============================================"
echo ""

DB_NAME="pancake_sync"
DB_USER="postgres"
DB_PASSWORD="123456"
DB_HOST="localhost"
DB_PORT="5432"

export PGPASSWORD=$DB_PASSWORD

echo "Đang tạo database: $DB_NAME"
echo "User: $DB_USER"
echo ""

# Tạo database
psql -U $DB_USER -h $DB_HOST -p $DB_PORT -c "CREATE DATABASE $DB_NAME;" 2>/dev/null
if [ $? -ne 0 ]; then
    echo "Database có thể đã tồn tại hoặc có lỗi. Tiếp tục..."
fi

echo ""
echo "Đang tạo các bảng..."
echo ""

# Chạy script SQL
psql -U $DB_USER -h $DB_HOST -p $DB_PORT -d $DB_NAME -f create_database.sql

if [ $? -eq 0 ]; then
    echo ""
    echo "============================================"
    echo "Tạo database và bảng thành công!"
    echo "============================================"
else
    echo ""
    echo "============================================"
    echo "Có lỗi xảy ra khi tạo database/bảng"
    echo "============================================"
fi

unset PGPASSWORD

