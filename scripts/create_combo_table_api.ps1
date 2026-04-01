# Script để gọi API tạo bảng combo
Write-Host "============================================"
Write-Host "Tạo bảng combo qua API"
Write-Host "============================================"
Write-Host ""

$apiUrl = "http://localhost:3000/api/reports/create-combo-table"

Write-Host "Đang gọi API: $apiUrl"
Write-Host ""

try {
    $response = Invoke-RestMethod -Uri $apiUrl -Method POST -ContentType "application/json"
    
    if ($response.Success) {
        Write-Host "✅ THÀNH CÔNG!" -ForegroundColor Green
        Write-Host $response.Message
        Write-Host ""
        Write-Host "Bảng combo đã được tạo trong database!"
    } else {
        Write-Host "❌ LỖI!" -ForegroundColor Red
        Write-Host $response.Message
    }
}
catch {
    Write-Host "❌ LỖI KẾT NỐI!" -ForegroundColor Red
    Write-Host ""
    Write-Host "Chi tiết lỗi:"
    Write-Host $_.Exception.Message
    Write-Host ""
    Write-Host "Vui lòng kiểm tra:"
    Write-Host "1. Backend đang chạy chưa? (http://localhost:3000)"
    Write-Host "2. Kết nối database có đúng không?"
    Write-Host "3. User có quyền tạo bảng không?"
    Write-Host ""
    Write-Host "Để chạy backend:"
    Write-Host "  cd src/PancakeSync.Web"
    Write-Host "  dotnet run"
}

Write-Host ""
Write-Host "============================================"

