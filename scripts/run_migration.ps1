# PowerShell script để chạy migration SQL
$connectionString = "Server=100.70.133.122;Port=3306;Database=pos_db;User Id=root;Password=123123123;SslMode=None;"
$scriptPath = "scripts/migrate_product_substitutions_to_groups.sql"

Write-Host "🔍 Đang đọc migration script..." -ForegroundColor Cyan
$script = Get-Content $scriptPath -Raw

Write-Host "🔍 Đang kết nối database..." -ForegroundColor Cyan

try {
    # Sử dụng .NET MySqlConnector nếu có
    Add-Type -Path "src\PancakeSync.Web\bin\Debug\net8.0\MySqlConnector.dll" -ErrorAction SilentlyContinue
    
    $connection = New-Object MySqlConnector.MySqlConnection($connectionString)
    $connection.Open()
    Write-Host "✅ Kết nối database thành công!" -ForegroundColor Green
    
    # Tách script thành các câu lệnh
    $statements = $script -split ';' | Where-Object { $_.Trim() -ne '' -and $_ -notmatch '^\s*--' }
    
    Write-Host "🔍 Đã tách thành $($statements.Count) câu lệnh SQL" -ForegroundColor Cyan
    
    foreach ($statement in $statements) {
        $stmt = $statement.Trim()
        if ([string]::IsNullOrWhiteSpace($stmt) -or $stmt.StartsWith('--')) {
            continue
        }
        
        try {
            $preview = if ($stmt.Length -gt 50) { $stmt.Substring(0, 50) + "..." } else { $stmt }
            Write-Host "🔍 Đang chạy: $preview" -ForegroundColor Yellow
            
            $command = New-Object MySqlConnector.MySqlCommand($stmt, $connection)
            $command.ExecuteNonQuery() | Out-Null
            Write-Host "✅ Thành công!" -ForegroundColor Green
        }
        catch {
            if ($_.Exception.Message -match "already exists|Unknown column|doesn't exist") {
                Write-Host "⚠️  Bỏ qua (đã tồn tại hoặc không cần thiết): $($_.Exception.Message)" -ForegroundColor Yellow
            }
            else {
                Write-Host "❌ Lỗi: $($_.Exception.Message)" -ForegroundColor Red
                throw
            }
        }
    }
    
    $connection.Close()
    Write-Host "✅ Migration hoàn tất!" -ForegroundColor Green
}
catch {
    Write-Host "❌ Lỗi: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "StackTrace: $($_.Exception.StackTrace)" -ForegroundColor Red
    Write-Host ""
    Write-Host "💡 Vui lòng chạy script SQL trực tiếp trong DBeaver hoặc MySQL client:" -ForegroundColor Yellow
    Write-Host "   File: $scriptPath" -ForegroundColor Yellow
    exit 1
}
