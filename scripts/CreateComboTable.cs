using System;
using System.IO;
using MySql.Data.MySqlClient;

class CreateComboTable
{
    static void Main(string[] args)
    {
        string connectionString = "Server=100.70.133.122;Port=3306;Database=pos_db;User Id=root;Password=123123123;SslMode=None;";
        string sqlScript = File.ReadAllText("create_combo_table.sql");

        Console.WriteLine("============================================");
        Console.WriteLine("Tạo bảng combo trong database MariaDB");
        Console.WriteLine("============================================");
        Console.WriteLine();
        Console.WriteLine("Đang kết nối đến database...");
        Console.WriteLine("Server: 100.70.133.122:3306");
        Console.WriteLine("Database: pos_db");
        Console.WriteLine();

        try
        {
            using (var connection = new MySqlConnection(connectionString))
            {
                connection.Open();
                Console.WriteLine("✅ Kết nối thành công!");
                Console.WriteLine();

                // Chạy script SQL
                var commands = sqlScript.Split(';', StringSplitOptions.RemoveEmptyEntries);
                foreach (var command in commands)
                {
                    var trimmedCommand = command.Trim();
                    if (!string.IsNullOrWhiteSpace(trimmedCommand) && !trimmedCommand.StartsWith("--"))
                    {
                        using (var cmd = new MySqlCommand(trimmedCommand, connection))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }
                }

                Console.WriteLine("✅ THÀNH CÔNG! Bảng combo đã được tạo.");
                Console.WriteLine("============================================");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("❌ LỖI: " + ex.Message);
            Console.WriteLine();
            Console.WriteLine("Chi tiết:");
            Console.WriteLine(ex.ToString());
            Environment.Exit(1);
        }
    }
}

