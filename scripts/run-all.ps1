# Script de chay ca Web API va Frontend
# Su dung: .\scripts\run-all.ps1

$ErrorActionPreference = "Stop"

Write-Host "Starting Web API and Frontend..." -ForegroundColor Green
Write-Host ""

# Chay Web API trong background
Write-Host "1. Starting Web API..." -ForegroundColor Cyan
$webApiJob = Start-Job -ScriptBlock {
    $webPath = Join-Path $using:PSScriptRoot "..\src\PancakeSync.Web"
    Set-Location $webPath
    dotnet run 2>&1
}

Start-Sleep -Seconds 5

# Chay Frontend
Write-Host "2. Starting Frontend..." -ForegroundColor Cyan
$frontendPath = Join-Path $PSScriptRoot "..\frontend"
Set-Location $frontendPath

if (-not (Test-Path "node_modules")) {
    Write-Host "Installing frontend dependencies..." -ForegroundColor Yellow
    & 'C:\Program Files\nodejs\npm.cmd' install
}

Write-Host ""
Write-Host "Services started!" -ForegroundColor Green
Write-Host "   Web API: http://localhost:5163" -ForegroundColor Cyan
Write-Host "   Frontend: http://localhost:3000" -ForegroundColor Cyan
Write-Host ""
Write-Host "Press Ctrl+C to stop all services" -ForegroundColor Yellow
Write-Host ""

# Chay frontend (blocking)
& 'C:\Program Files\nodejs\npm.cmd' run dev

# Cleanup khi dung
Write-Host "Stopping services..." -ForegroundColor Yellow
Stop-Job $webApiJob -ErrorAction SilentlyContinue
Remove-Job $webApiJob -ErrorAction SilentlyContinue

