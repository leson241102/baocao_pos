# Script PowerShell để chạy insert_test_data.sql vào MariaDB
# Connection string từ appsettings.json:
# Server=100.70.133.122;Port=3306;Database=pos_db;User Id=root;Password=123123123;SslMode=None;

$server = "100.70.133.122"
$port = "3306"
$database = "pos_db"
$user = "root"
$password = "123123123"
$sqlFile = Join-Path $PSScriptRoot "insert_test_data.sql"

Write-Host "🔍 Đang kiểm tra MySQL client..." -ForegroundColor Cyan

# Kiểm tra xem mysql command có sẵn không
$mysqlPath = Get-Command mysql -ErrorAction SilentlyContinue
if (-not $mysqlPath) {
    Write-Host "❌ Không tìm thấy MySQL client (mysql command)" -ForegroundColor Red
    Write-Host "💡 Vui lòng cài đặt MySQL client hoặc MariaDB client" -ForegroundColor Yellow
    Write-Host "   Hoặc chạy script SQL trực tiếp trong DBeaver/MySQL Workbench" -ForegroundColor Yellow
    exit 1
}

Write-Host "✅ Tìm thấy MySQL client tại: $($mysqlPath.Source)" -ForegroundColor Green
Write-Host ""
Write-Host "📝 Đang chạy script SQL: $sqlFile" -ForegroundColor Cyan
Write-Host "   Server: $server`:$port" -ForegroundColor Gray
Write-Host "   Database: $database" -ForegroundColor Gray
Write-Host "   User: $user" -ForegroundColor Gray
Write-Host ""

# Chạy SQL script
$env:MYSQL_PWD = $password
$result = mysql -h $server -P $port -u $user $database -e "source $sqlFile" 2>&1

if ($LASTEXITCODE -eq 0) {
    Write-Host "✅ Đã chạy script SQL thành công!" -ForegroundColor Green
    Write-Host ""
    Write-Host "📊 Kết quả:" -ForegroundColor Cyan
    $result | ForEach-Object { Write-Host $_ }
} else {
    Write-Host "❌ Lỗi khi chạy script SQL:" -ForegroundColor Red
    $result | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    exit 1
}

# Xóa password khỏi environment variable
Remove-Item Env:\MYSQL_PWD

Write-Host ""
Write-Host "✅ Hoàn thành!" -ForegroundColor Green
