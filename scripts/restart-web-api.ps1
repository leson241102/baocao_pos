# Script để restart Web API
# Sử dụng: .\scripts\restart-web-api.ps1

$ErrorActionPreference = "Stop"

Write-Host "Restarting Web API..." -ForegroundColor Green
Write-Host ""

# Tìm và dừng process PancakeSync.Web đang chạy
Write-Host "1. Stopping existing Web API processes..." -ForegroundColor Yellow
$processes = Get-Process -Name "PancakeSync.Web" -ErrorAction SilentlyContinue
if ($processes) {
    foreach ($proc in $processes) {
        Write-Host "   Stopping process ID: $($proc.Id)" -ForegroundColor Cyan
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Seconds 2
    Write-Host "   All processes stopped." -ForegroundColor Green
} else {
    Write-Host "   No running processes found." -ForegroundColor Gray
}

# Chuyển đến thư mục Web project
$webPath = Join-Path $PSScriptRoot "..\src\PancakeSync.Web"
Set-Location $webPath

# Kiểm tra appsettings.json
if (-not (Test-Path "appsettings.json")) {
    Write-Host "ERROR: appsettings.json not found!" -ForegroundColor Red
    Write-Host "Please create appsettings.json with database configuration" -ForegroundColor Yellow
    exit 1
}

# Chạy dotnet
Write-Host ""
Write-Host "2. Starting Web API..." -ForegroundColor Yellow
Write-Host "   Web API: http://localhost:5163" -ForegroundColor Cyan
Write-Host "   Swagger UI: http://localhost:5163/swagger" -ForegroundColor Cyan
Write-Host ""
Write-Host "Press Ctrl+C to stop" -ForegroundColor Yellow
Write-Host ""

dotnet run

