# Script tự động setup và sync Pancake POS
# Kiểm tra PostgreSQL, tạo database, và chạy sync

Write-Host "============================================" -ForegroundColor Cyan
Write-Host "Pancake POS Sync - Auto Setup" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host ""

# Bước 1: Kiểm tra PostgreSQL Service
Write-Host "[1/5] Kiểm tra PostgreSQL Service..." -ForegroundColor Yellow

$postgresServices = Get-Service -Name "*postgres*" -ErrorAction SilentlyContinue

if ($postgresServices) {
    Write-Host "   Tìm thấy PostgreSQL service(s):" -ForegroundColor Green
    foreach ($service in $postgresServices) {
        Write-Host "   - $($service.Name): $($service.Status)" -ForegroundColor Gray
        
        if ($service.Status -ne "Running") {
            Write-Host "   Đang start service: $($service.Name)..." -ForegroundColor Yellow
            try {
                Start-Service -Name $service.Name -ErrorAction Stop
                Write-Host "   ✅ Service đã được start!" -ForegroundColor Green
            }
            catch {
                Write-Host "   ❌ Không thể start service: $_" -ForegroundColor Red
                Write-Host "   Vui lòng start PostgreSQL service thủ công" -ForegroundColor Yellow
                exit 1
            }
        }
        else {
            Write-Host "   ✅ Service đang chạy" -ForegroundColor Green
        }
    }
}
else {
    Write-Host "   ⚠️  Không tìm thấy PostgreSQL service" -ForegroundColor Yellow
    Write-Host "   Có thể PostgreSQL chưa được cài đặt hoặc service có tên khác" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "   Vui lòng:" -ForegroundColor Yellow
    Write-Host "   1. Cài đặt PostgreSQL từ: https://www.postgresql.org/download/windows/" -ForegroundColor Cyan
    Write-Host "   2. Hoặc start PostgreSQL service thủ công" -ForegroundColor Cyan
    Write-Host ""
    $continue = Read-Host "   Bạn có muốn tiếp tục (có thể sẽ lỗi)? (y/n)"
    if ($continue -ne "y" -and $continue -ne "Y") {
        exit 1
    }
}

# Bước 2: Kiểm tra kết nối PostgreSQL
Write-Host ""
Write-Host "[2/5] Kiểm tra kết nối PostgreSQL (port 5432)..." -ForegroundColor Yellow

$connectionTest = Test-NetConnection -ComputerName localhost -Port 5432 -InformationLevel Quiet -WarningAction SilentlyContinue

if ($connectionTest) {
    Write-Host "   ✅ PostgreSQL đang lắng nghe trên port 5432" -ForegroundColor Green
}
else {
    Write-Host "   ❌ Không thể kết nối đến PostgreSQL trên port 5432" -ForegroundColor Red
    Write-Host "   Vui lòng kiểm tra:" -ForegroundColor Yellow
    Write-Host "   - PostgreSQL service đã start chưa?" -ForegroundColor Cyan
    Write-Host "   - Port 5432 có bị firewall chặn không?" -ForegroundColor Cyan
    Write-Host "   - PostgreSQL có đang chạy trên port khác không?" -ForegroundColor Cyan
    exit 1
}

# Bước 3: Kiểm tra database có tồn tại không
Write-Host ""
Write-Host "[3/5] Kiểm tra database 'pancake_sync'..." -ForegroundColor Yellow

# Thử kết nối và kiểm tra database
$env:PGPASSWORD = "123456"
$dbCheck = & psql -U postgres -h localhost -p 5432 -lqt 2>$null | Select-String "pancake_sync"

if ($dbCheck) {
    Write-Host "   ✅ Database 'pancake_sync' đã tồn tại" -ForegroundColor Green
}
else {
    Write-Host "   ⚠️  Database 'pancake_sync' chưa tồn tại" -ForegroundColor Yellow
    Write-Host "   Đang tạo database..." -ForegroundColor Yellow
    
    $createDbResult = & psql -U postgres -h localhost -p 5432 -c "CREATE DATABASE pancake_sync;" 2>&1
    
    if ($LASTEXITCODE -eq 0) {
        Write-Host "   ✅ Database đã được tạo!" -ForegroundColor Green
    }
    else {
        Write-Host "   ❌ Lỗi khi tạo database:" -ForegroundColor Red
        Write-Host $createDbResult -ForegroundColor Red
        Write-Host ""
        Write-Host "   Vui lòng tạo database thủ công:" -ForegroundColor Yellow
        Write-Host "   psql -U postgres -c 'CREATE DATABASE pancake_sync;'" -ForegroundColor Cyan
        exit 1
    }
}

$env:PGPASSWORD = ""

# Bước 4: Tạo các bảng
Write-Host ""
Write-Host "[4/5] Tạo các bảng trong database..." -ForegroundColor Yellow

$createTablesResult = dotnet run --project src\PancakeSync.Console -- --create-db 2>&1

if ($LASTEXITCODE -eq 0) {
    Write-Host "   ✅ Các bảng đã được tạo thành công!" -ForegroundColor Green
}
else {
    Write-Host "   ❌ Lỗi khi tạo bảng:" -ForegroundColor Red
    Write-Host $createTablesResult -ForegroundColor Red
    exit 1
}

# Bước 5: Chạy sync lần đầu
Write-Host ""
Write-Host "[5/5] Chạy sync lần đầu (kéo 30 ngày gần nhất)..." -ForegroundColor Yellow
Write-Host ""

$syncResult = dotnet run --project src\PancakeSync.Console -- --initial 2>&1

if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "============================================" -ForegroundColor Green
    Write-Host "✅ HOÀN THÀNH! Sync đã chạy thành công!" -ForegroundColor Green
    Write-Host "============================================" -ForegroundColor Green
}
else {
    Write-Host ""
    Write-Host "============================================" -ForegroundColor Red
    Write-Host "❌ Có lỗi xảy ra khi sync" -ForegroundColor Red
    Write-Host "============================================" -ForegroundColor Red
    Write-Host $syncResult -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "Để chạy sync incremental (chỉ dữ liệu mới):" -ForegroundColor Cyan
Write-Host "  dotnet run --project src\PancakeSync.Console" -ForegroundColor Yellow
Write-Host ""
