# Script nhanh để chạy sync (giả định PostgreSQL đã chạy và database đã có)
# PowerShell Script

Write-Host "===========================================" -ForegroundColor Cyan
Write-Host "Pancake Sync - Quick Sync" -ForegroundColor Cyan
Write-Host "===========================================" -ForegroundColor Cyan
Write-Host ""

$syncType = $args[0]

if ($null -eq $syncType -or $syncType -eq "--initial" -or $syncType -eq "-i") {
    Write-Host "🔄 Chạy Initial Sync (kéo 30 ngày gần nhất)..." -ForegroundColor Yellow
    dotnet run --project src\PancakeSync.Console -- --initial
}
else {
    Write-Host "🔄 Chạy Incremental Sync (chỉ dữ liệu mới/thay đổi)..." -ForegroundColor Yellow
    dotnet run --project src\PancakeSync.Console
}

if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "✅ Sync hoàn tất!" -ForegroundColor Green
}
else {
    Write-Host ""
    Write-Host "❌ Có lỗi xảy ra khi sync" -ForegroundColor Red
    exit 1
}

