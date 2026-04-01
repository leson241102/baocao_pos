# Script de chay Web API
# Su dung: .\scripts\run-web-api.ps1

$ErrorActionPreference = "Stop"

Write-Host "Starting Web API Server..." -ForegroundColor Green

# Chuyen den thu muc Web project
$webPath = Join-Path $PSScriptRoot "..\src\PancakeSync.Web"
Set-Location $webPath

# Kiem tra appsettings.json
if (-not (Test-Path "appsettings.json")) {
    Write-Host "ERROR: appsettings.json not found!" -ForegroundColor Red
    Write-Host "Please create appsettings.json with database configuration" -ForegroundColor Yellow
    exit 1
}

# Chay dotnet
Write-Host "Starting ASP.NET Core Web API on http://localhost:5163" -ForegroundColor Cyan
Write-Host "Swagger UI: http://localhost:5163/swagger" -ForegroundColor Cyan
Write-Host ""

dotnet run

