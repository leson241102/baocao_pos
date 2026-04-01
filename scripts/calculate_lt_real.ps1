# Script để tính LT_Real cho tất cả customers
# Sử dụng: .\scripts\calculate_lt_real.ps1

$apiUrl = "http://localhost:3000/api/reports/calculate-lt-real"

Write-Host "🔄 Đang tính LT_Real cho tất cả customers..." -ForegroundColor Yellow
Write-Host "API URL: $apiUrl" -ForegroundColor Gray

try {
    $response = Invoke-RestMethod -Uri $apiUrl -Method Post -ContentType "application/json" -TimeoutSec 3600
    
    if ($response.Success) {
        Write-Host "✅ Thành công!" -ForegroundColor Green
        Write-Host "   Message: $($response.Message)" -ForegroundColor Green
        Write-Host "   Đã cập nhật: $($response.UpdatedCount) / $($response.TotalCount) customers" -ForegroundColor Green
    } else {
        Write-Host "❌ Lỗi: $($response.Message)" -ForegroundColor Red
    }
} catch {
    Write-Host "❌ Lỗi khi gọi API:" -ForegroundColor Red
    Write-Host "   $($_.Exception.Message)" -ForegroundColor Red
    
    if ($_.Exception.Response) {
        $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
        $responseBody = $reader.ReadToEnd()
        Write-Host "   Response: $responseBody" -ForegroundColor Red
    }
}

Write-Host "`nNhấn phím bất kỳ để thoát..."
$null = $Host.UI.RawUI.ReadKey("NoEcho,IncludeKeyDown")

