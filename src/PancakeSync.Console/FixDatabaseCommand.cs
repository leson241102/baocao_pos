using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using PancakeSync.Core.Configuration;

namespace PancakeSync.Console;

/// <summary>
/// Command để sửa định dạng các cột trong database
/// </summary>
public class FixDatabaseCommand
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

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<FixDatabaseCommand>>();

        try
        {
            logger.LogInformation("=== Sửa định dạng các cột trong Database ===");
            logger.LogInformation("Provider: {Provider}", dbConfig.Provider);
            logger.LogInformation("Database: {Database}", ExtractDatabaseName(dbConfig.ConnectionString));
            logger.LogInformation("");

            if (dbConfig.Provider != "PostgreSQL")
            {
                logger.LogWarning("Script này chỉ hỗ trợ PostgreSQL");
                return;
            }

            // Đọc script fix
            var fixScriptPath = FindScriptFile("fix_column_types.sql");
            if (fixScriptPath == null)
            {
                logger.LogError("❌ Không tìm thấy file script: fix_column_types.sql");
                return;
            }

            var fixScript = await File.ReadAllTextAsync(fixScriptPath);
            logger.LogInformation("✅ Đã đọc script sửa định dạng");

            // Kết nối và chạy script
            using var connection = new NpgsqlConnection(dbConfig.ConnectionString);
            await connection.OpenAsync();

            logger.LogInformation("🔄 Đang sửa định dạng các cột...");
            await using var command = new NpgsqlCommand(fixScript, connection);
            await command.ExecuteNonQueryAsync();
            logger.LogInformation("✅ Đã sửa định dạng các cột thành công!");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "❌ Lỗi khi sửa định dạng database: {Message}", ex.Message);
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }

    private static string? FindScriptFile(string fileName)
    {
        // Thử các đường dẫn khác nhau
        var paths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "scripts", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "scripts", fileName),
            Path.Combine(AppContext.BaseDirectory, "scripts", fileName)
        };

        foreach (var path in paths)
        {
            var fullPath = Path.GetFullPath(path);
            if (File.Exists(fullPath))
            {
                return fullPath;
            }
        }

        return null;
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

