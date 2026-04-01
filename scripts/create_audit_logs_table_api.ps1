# =============================================
# Script PowerShell để tạo bảng audit_logs qua API
# =============================================

$apiUrl = "http://localhost:3000/api/reports/create-audit-logs-table"

Write-Host "Đang tạo bảng audit_logs..."
Write-Host "API URL: $apiUrl"
Write-Host ""

try {
    $response = Invoke-RestMethod -Uri $apiUrl -Method POST -ContentType "application/json"
    
    if ($response.Success) {
        Write-Host "✅ THÀNH CÔNG!" -ForegroundColor Green
        Write-Host "Message: $($response.Message)" -ForegroundColor Green
    } else {
        Write-Host "❌ LỖI!" -ForegroundColor Red
        Write-Host "Message: $($response.Message)" -ForegroundColor Red
    }
} catch {
    Write-Host "❌ LỖI KHI GỌI API!" -ForegroundColor Red
    Write-Host "Error: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Write-Host "Vui lòng đảm bảo backend đang chạy trên port 3000"
}

