using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Api;
using PancakeSync.Infrastructure.Data;
using PancakeSync.Service;

namespace PancakeSync.Console;

class Program
{
    static async Task Main(string[] args)
    {
        // Load configuration
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();


        // Setup services
        var services = new ServiceCollection();

        // Configuration
        var pancakeConfig = configuration.GetSection("Pancake").Get<PancakeConfig>() 
            ?? throw new InvalidOperationException("Pancake configuration is required");
        var dbConfig = configuration.GetSection("Database").Get<DatabaseConfig>() 
            ?? throw new InvalidOperationException("Database configuration is required");
        var syncConfig = configuration.GetSection("Sync").Get<SyncConfig>() 
            ?? new SyncConfig();

        services.AddSingleton(pancakeConfig);
        services.AddSingleton(dbConfig);
        services.AddSingleton(syncConfig);

        // Logging
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.AddConfiguration(configuration.GetSection("Logging"));
        });

        // HTTP Client
        services.AddHttpClient<IPancakeApiClient, PancakeApiClient>();

        // Database
        services.AddSyncDbContext(dbConfig);

        // Services
        services.AddScoped<ISyncService, SyncService>();

        var serviceProvider = services.BuildServiceProvider();

        // Check commands
        if (args.Contains("--create-db", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--create-database", StringComparer.OrdinalIgnoreCase))
        {
            await CreateDatabaseCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--update-db", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--update-database", StringComparer.OrdinalIgnoreCase))
        {
            await UpdateDatabaseCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--run-migration", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
        {
            await RunMigrationCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--recreate-db", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--recreate-database", StringComparer.OrdinalIgnoreCase))
        {
            await RecreateDatabaseCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--fix-db", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--fix-database", StringComparer.OrdinalIgnoreCase))
        {
            await FixDatabaseCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--delete-data-sync-customers", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--delete-and-sync", StringComparer.OrdinalIgnoreCase))
        {
            await DeleteDataAndSyncCustomersCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--delete-and-sync-by-date", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--sync-date-range", StringComparer.OrdinalIgnoreCase))
        {
            await DeleteDataAndSyncByDateRangeCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--debug-orders", StringComparer.OrdinalIgnoreCase))
        {
            await DebugOrdersCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--find-missing-orders", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--check-missing", StringComparer.OrdinalIgnoreCase))
        {
            await FindMissingOrdersCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--sync-missing-orders", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--fix-missing", StringComparer.OrdinalIgnoreCase))
        {
            await SyncMissingOrdersCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--check-sync", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--check-completeness", StringComparer.OrdinalIgnoreCase))
        {
            await CheckSyncCompletenessCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--count-orders-api", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--count-api", StringComparer.OrdinalIgnoreCase))
        {
            await CountOrdersFromApiCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--export-orders-excel", StringComparer.OrdinalIgnoreCase) ||
            args.Contains("--export-excel", StringComparer.OrdinalIgnoreCase))
        {
            await ExportOrdersToExcelCommand.ExecuteAsync(args);
            return;
        }

        if (args.Contains("--debug-lt-user", StringComparer.OrdinalIgnoreCase))
        {
            await DebugLtForUserCommand.ExecuteAsync(args);
            return;
        }

        // Check if initial sync
        bool isInitialSync = args.Contains("--initial", StringComparer.OrdinalIgnoreCase) ||
                            args.Contains("-i", StringComparer.OrdinalIgnoreCase);

        // Parse days parameter
        int? days = null;
        var daysIndex = Array.FindIndex(args, arg => 
            arg.Equals("--days", StringComparison.OrdinalIgnoreCase) ||
            arg.Equals("--last-days", StringComparison.OrdinalIgnoreCase) ||
            arg.Equals("-d", StringComparison.OrdinalIgnoreCase));
        
        if (daysIndex >= 0 && daysIndex < args.Length - 1)
        {
            if (int.TryParse(args[daysIndex + 1], out int daysValue) && daysValue > 0)
            {
                days = daysValue;
            }
        }

        var logger = serviceProvider.GetRequiredService<ILogger<Program>>();
        var syncService = serviceProvider.GetRequiredService<ISyncService>();

        try
        {
            logger.LogInformation("=== Pancake Sync Service ===");
            if (days.HasValue)
            {
                logger.LogInformation("Mode: Sync {Days} ngày gần nhất", days.Value);
            }
            else
            {
                logger.LogInformation("Mode: {Mode}", isInitialSync ? "Initial Sync" : "Incremental Sync");
            }

            // Ensure database is created
            using (var scope = serviceProvider.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<SyncDbContext>();
                await dbContext.Database.EnsureCreatedAsync();
                logger.LogInformation("Database connection verified");
            }

            // Run sync
            await syncService.SyncAllAsync(isInitialSync, days);

            logger.LogInformation("=== Sync Completed Successfully ===");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fatal error occurred during sync");
            Environment.ExitCode = 1;
        }
        finally
        {
            await serviceProvider.DisposeAsync();
        }
    }
}

