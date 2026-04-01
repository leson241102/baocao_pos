using System;
using System.IO;
using MySqlConnector;

class Program
{
    static void Main(string[] args)
    {
        string connectionString = "Server=100.70.133.122;Port=3306;Database=pos_db;User Id=root;Password=123123123;SslMode=None;";
        string scriptPath = "scripts/migrate_product_substitutions_to_groups.sql";
        
        try
        {
            Console.WriteLine("🔍 Đang đọc migration script...");
            string script = File.ReadAllText(scriptPath);
            
            Console.WriteLine("🔍 Đang kết nối database...");
            using var connection = new MySqlConnection(connectionString);
            connection.Open();
            Console.WriteLine("✅ Kết nối database thành công!");
            
            // Tách script thành các câu lệnh (phân tách bằng ;)
            var statements = script.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s) && !s.StartsWith("--"))
                .ToList();
            
            Console.WriteLine($"🔍 Đã tách thành {statements.Count} câu lệnh SQL");
            
            foreach (var statement in statements)
            {
                if (string.IsNullOrWhiteSpace(statement) || statement.StartsWith("--"))
                    continue;
                    
                try
                {
                    Console.WriteLine($"🔍 Đang chạy: {statement.Substring(0, Math.Min(50, statement.Length))}...");
                    using var command = new MySqlCommand(statement, connection);
                    command.ExecuteNonQuery();
                    Console.WriteLine("✅ Thành công!");
                }
                catch (Exception ex)
                {
                    // Một số lệnh có thể fail nếu đã tồn tại (như CREATE TABLE IF NOT EXISTS)
                    if (ex.Message.Contains("already exists") || ex.Message.Contains("Unknown column"))
                    {
                        Console.WriteLine($"⚠️  Bỏ qua (đã tồn tại hoặc không cần thiết): {ex.Message}");
                    }
                    else
                    {
                        Console.WriteLine($"❌ Lỗi: {ex.Message}");
                        throw;
                    }
                }
            }
            
            Console.WriteLine("✅ Migration hoàn tất!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Lỗi: {ex.Message}");
            Console.WriteLine($"StackTrace: {ex.StackTrace}");
            Environment.Exit(1);
        }
    }
}

