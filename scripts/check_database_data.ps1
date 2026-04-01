# Script kiểm tra dữ liệu trong database
$connectionString = "Host=localhost;Port=8668;Database=pancake_sync;Username=postgres;Password=123456"

Write-Host "=========================================" -ForegroundColor Cyan
Write-Host "KIỂM TRA DỮ LIỆU TRONG DATABASE" -ForegroundColor Cyan
Write-Host "=========================================" -ForegroundColor Cyan
Write-Host ""

# Kiểm tra số lượng users
Write-Host "1. Số lượng users:" -ForegroundColor Yellow
$usersQuery = "SELECT COUNT(*) as count FROM users WHERE is_active = true;"
Write-Host "   Query: $usersQuery"

# Kiểm tra số lượng users có số điện thoại trong tên
Write-Host "2. Số lượng users có số điện thoại trong tên (không có 'sale' hoặc 'ads'):" -ForegroundColor Yellow
$usersFilteredQuery = @"
SELECT COUNT(*) as count 
FROM users 
WHERE is_active = true 
  AND full_name IS NOT NULL 
  AND full_name ~ '[0-9]' 
  AND full_name !~* 'sale' 
  AND full_name !~* 'ads';
"@
Write-Host "   Query: $usersFilteredQuery"

# Kiểm tra số lượng orders trong tháng 1/2026
Write-Host "3. Số lượng orders trong tháng 1/2026:" -ForegroundColor Yellow
$ordersQuery = @"
SELECT COUNT(*) as count 
FROM orders 
WHERE created_at >= '2026-01-01' 
  AND created_at <= '2026-01-31 23:59:59';
"@
Write-Host "   Query: $ordersQuery"

# Kiểm tra số lượng orders có UserId không null
Write-Host "4. Số lượng orders có UserId không null trong tháng 1/2026:" -ForegroundColor Yellow
$ordersWithUserIdQuery = @"
SELECT COUNT(*) as count 
FROM orders 
WHERE created_at >= '2026-01-01' 
  AND created_at <= '2026-01-31 23:59:59'
  AND user_id IS NOT NULL;
"@
Write-Host "   Query: $ordersWithUserIdQuery"

# Kiểm tra số lượng orders theo từng user
Write-Host "5. Top 10 users có nhiều orders nhất trong tháng 1/2026:" -ForegroundColor Yellow
$topUsersQuery = @"
SELECT 
    u.id,
    u.full_name,
    COUNT(o.id) as order_count
FROM users u
LEFT JOIN orders o ON o.user_id = u.id 
    AND o.created_at >= '2026-01-01' 
    AND o.created_at <= '2026-01-31 23:59:59'
WHERE u.is_active = true
GROUP BY u.id, u.full_name
ORDER BY order_count DESC
LIMIT 10;
"@
Write-Host "   Query: $topUsersQuery"

Write-Host ""
Write-Host "Để chạy các query này, bạn cần:" -ForegroundColor Green
Write-Host "1. Mở psql: psql -h localhost -p 8668 -U postgres -d pancake_sync" -ForegroundColor White
Write-Host "2. Chạy từng query ở trên" -ForegroundColor White
Write-Host ""
Write-Host "Hoặc sử dụng pgAdmin hoặc DBeaver để kết nối và chạy query." -ForegroundColor Green

