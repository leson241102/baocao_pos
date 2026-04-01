# Migration Scripts

## migrate_fix_data_types.sql

Script này cập nhật kiểu dữ liệu trong database để match với Entity và Model mới.

### Các thay đổi:

1. **order_items.returned_count**: Bỏ DEFAULT 0, cho phép NULL
2. **order_items.return_quantity**: Bỏ DEFAULT 0, cho phép NULL  
3. **order_items.returning_quantity**: Bỏ DEFAULT 0, cho phép NULL
4. **order_items.exchange_count**: Bỏ DEFAULT 0, cho phép NULL
5. **order_items.measure_group_id**: Đảm bảo là BIGINT (không phải INTEGER)

### Cách chạy:

```bash
# Windows
psql -U postgres -d pancake_sync -f scripts/migrate_fix_data_types.sql

# Linux/Mac
psql -U postgres -d pancake_sync -f scripts/migrate_fix_data_types.sql
```

### Lưu ý:

- Script này an toàn để chạy nhiều lần (idempotent)
- Script sử dụng DO blocks để kiểm tra trước khi alter
- Nếu database mới, không cần chạy script này, chỉ cần chạy `create_database_normalized.sql`

### Kiểm tra sau khi chạy:

```sql
-- Kiểm tra order_items schema
SELECT 
    column_name, 
    data_type, 
    is_nullable, 
    column_default
FROM information_schema.columns 
WHERE table_name = 'order_items' 
AND column_name IN ('returned_count', 'return_quantity', 'returning_quantity', 'exchange_count', 'measure_group_id')
ORDER BY column_name;
```

