# Script de chay Frontend
# Su dung: .\scripts\run-frontend.ps1

$ErrorActionPreference = "Stop"

Write-Host "Starting Frontend Development Server..." -ForegroundColor Green

# Chuyen den thu muc frontend
$frontendPath = Join-Path $PSScriptRoot "..\frontend"
Set-Location $frontendPath

# Kiem tra node_modules
if (-not (Test-Path "node_modules")) {
    Write-Host "Installing dependencies..." -ForegroundColor Yellow
    & 'C:\Program Files\nodejs\npm.cmd' install
}

# Chay dev server
Write-Host "Starting Vite dev server on http://localhost:3000" -ForegroundColor Cyan
Write-Host "WARNING: Make sure Web API is running on http://localhost:5163" -ForegroundColor Yellow
Write-Host ""

& 'C:\Program Files\nodejs\npm.cmd' run dev

