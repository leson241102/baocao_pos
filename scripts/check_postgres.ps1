# Script kiểm tra và start PostgreSQL nhanh

Write-Host "Kiểm tra PostgreSQL..." -ForegroundColor Cyan

# Tìm PostgreSQL service
$services = Get-Service -Name "*postgres*" -ErrorAction SilentlyContinue

if (-not $services) {
    Write-Host "❌ Không tìm thấy PostgreSQL service" -ForegroundColor Red
    Write-Host "Vui lòng cài đặt PostgreSQL trước" -ForegroundColor Yellow
    exit 1
}

foreach ($service in $services) {
    Write-Host "Service: $($service.Name) - Status: $($service.Status)" -ForegroundColor Gray
    
    if ($service.Status -ne "Running") {
        Write-Host "Đang start service..." -ForegroundColor Yellow
        try {
            Start-Service -Name $service.Name
            Write-Host "✅ Service đã được start!" -ForegroundColor Green
        }
        catch {
            Write-Host "❌ Lỗi: $_" -ForegroundColor Red
        }
    }
    else {
        Write-Host "✅ Service đang chạy" -ForegroundColor Green
    }
}

# Kiểm tra port
Write-Host ""
Write-Host "Kiểm tra port 5432..." -ForegroundColor Cyan
$portTest = Test-NetConnection -ComputerName localhost -Port 5432 -InformationLevel Quiet -WarningAction SilentlyContinue

if ($portTest) {
    Write-Host "✅ PostgreSQL đang lắng nghe trên port 5432" -ForegroundColor Green
}
else {
    Write-Host "❌ PostgreSQL không lắng nghe trên port 5432" -ForegroundColor Red
}
