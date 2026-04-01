using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PancakeSync.Core.Configuration;
using PancakeSync.Infrastructure.Data;

namespace PancakeSync.Console;

/// <summary>
/// Command để update database schema (thêm các columns còn thiếu)
/// </summary>
public class UpdateDatabaseCommand
{
    public static async Task ExecuteAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddEnvironmentVariables()
            .Build();

        var dbConfig = configuration.GetSection("Database").Get<DatabaseConfig>()
            ?? throw new InvalidOperationException("Database configuration is required");

        var services = new ServiceCollection();
        services.AddSingleton(dbConfig);
        
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        services.AddSyncDbContext(dbConfig);

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<UpdateDatabaseCommand>>();

        try
        {
            logger.LogInformation("=== Cập nhật Database Schema ===");
            logger.LogInformation("Provider: {Provider}", dbConfig.Provider);
            logger.LogInformation("Database: {Database}", ExtractDatabaseName(dbConfig.ConnectionString));

            if (dbConfig.Provider != "PostgreSQL")
            {
                logger.LogWarning("Script này chỉ hỗ trợ PostgreSQL");
                return;
            }

            // Đọc script SQL
            var scriptPath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "scripts", "add_missing_columns.sql");
            if (!File.Exists(scriptPath))
            {
                scriptPath = Path.Combine(Directory.GetCurrentDirectory(), "scripts", "add_missing_columns.sql");
            }

            if (!File.Exists(scriptPath))
            {
                logger.LogError("Không tìm thấy file script: add_missing_columns.sql");
                return;
            }

            var script = await File.ReadAllTextAsync(scriptPath);
            logger.LogInformation("Đã đọc script SQL");

            // Kết nối và chạy script
            var builder = new NpgsqlConnectionStringBuilder(dbConfig.ConnectionString);
            using var connection = new NpgsqlConnection(dbConfig.ConnectionString);
            await connection.OpenAsync();

            logger.LogInformation("Đang chạy script SQL để thêm các columns còn thiếu...");
            await using var command = new NpgsqlCommand(script, connection);
            await command.ExecuteNonQueryAsync();

            logger.LogInformation("✅ Đã cập nhật database schema thành công!");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi cập nhật database: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }

    private static string ExtractDatabaseName(string connectionString)
    {
        var parts = connectionString.Split(';');
        foreach (var part in parts)
        {
            if (part.Trim().StartsWith("Database=", StringComparison.OrdinalIgnoreCase))
            {
                return part.Split('=')[1].Trim();
            }
        }
        return "Unknown";
    }
}

