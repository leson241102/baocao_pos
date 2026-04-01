using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Interfaces;
using PancakeSync.Infrastructure.Data;
using PancakeSync.Service;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;
using System.Net.Http.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Cho phép deserialize số lớn (long) từ JSON - mặc định .NET 8 đã hỗ trợ, nhưng đảm bảo không có vấn đề
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true; // Cho phép case-insensitive
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS để frontend có thể gọi API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Database Configuration
var dbConfig = builder.Configuration.GetSection("Database").Get<DatabaseConfig>()
    ?? throw new InvalidOperationException("Database configuration is required");
builder.Services.AddSingleton(dbConfig); // Đăng ký DatabaseConfig vào DI container

var isMariaDB = dbConfig.Provider.Equals("MariaDB", StringComparison.OrdinalIgnoreCase) 
    || dbConfig.Provider.Equals("MySQL", StringComparison.OrdinalIgnoreCase);

// Đăng ký DbContext tùy theo provider
if (isMariaDB)
{
    // MariaDB/MySQL: Sử dụng MariaDBSyncDbContext
    // Sử dụng ServerVersion cụ thể để tránh lỗi khi AutoDetect
    // MariaDB 10.x tương thích với MySQL 8.0
    var serverVersion = ServerVersion.Parse("8.0.33-mysql"); // MariaDB 10.x tương thích với MySQL 8.0
    builder.Services.AddDbContext<MariaDBSyncDbContext>(options =>
        options.UseMySql(
            dbConfig.ConnectionString,
            serverVersion,
            mySqlOptions => mySqlOptions.SchemaBehavior(MySqlSchemaBehavior.Ignore)));
    
    // Đăng ký SyncDbContext với null để tránh lỗi khi ReportsController được inject
    // (ReportsController sẽ không được sử dụng khi dùng MariaDB)
    builder.Services.AddDbContext<SyncDbContext>(options => { });
}
else
{
    // PostgreSQL hoặc SQL Server: Sử dụng SyncDbContext
    builder.Services.AddSyncDbContext(dbConfig);
    
    // Đăng ký MariaDBSyncDbContext với null để tránh lỗi khi ReportsControllerMariaDB được inject
    // (ReportsControllerMariaDB sẽ không được sử dụng khi dùng PostgreSQL/SQL Server)
    builder.Services.AddDbContext<MariaDBSyncDbContext>(options => { });
}

// Register Excel Import Service
builder.Services.AddScoped<IExcelImportService, ExcelImportService>();

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAll");

// Audit Logging Middleware - Log các request quan trọng vào database (IP, hành động, thời gian)
app.UseMiddleware<PancakeSync.Web.Middleware.AuditLoggingMiddleware>();

// Routing phải được config trước UseStaticFiles để API requests không bị chặn
app.UseRouting();
app.UseAuthorization();
app.MapControllers();

app.UseStaticFiles(); // Serve static files (HTML, CSS, JS)
app.UseDefaultFiles(); // Serve index.html as default

// Serve index.html for SPA routing
app.MapFallbackToFile("index.html");

// Tự động tính LT_Real cho tất cả customers khi khởi động (chỉ chạy 1 lần nếu chưa có)
if (isMariaDB)
{
    _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(5000); // Đợi 5 giây để đảm bảo app đã sẵn sàng
            
            using var scope = app.Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MariaDBSyncDbContext>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
            
            // Kiểm tra xem đã có customers có LT_Real chưa
            var hasLtReal = await dbContext.Customers
                .Where(c => c.LtReal.HasValue)
                .AnyAsync();
            
            if (!hasLtReal)
            {
                logger.LogInformation("🔄 Khởi động tính LT_Real cho tất cả customers trong background...");
                
                // Load combos từ database
                var combos = await dbContext.Combos.ToListAsync();
                var ltCombos = combos
                    .GroupBy(c => c.ComboName)
                    .Select(g => new
                    {
                        Id = g.First().Id,
                        Name = g.Key ?? "Combo",
                        Products = g.Select(c => new
                        {
                            ProductId = c.ProductId ?? string.Empty,
                            VariationId = c.VariationId ?? string.Empty,
                            MinQuantity = c.Quantity
                        }).ToList()
                    })
                    .ToList();
                
                // Lấy tất cả customers có orders
                var customersWithOrders = await dbContext.Customers
                    .Where(c => dbContext.Orders.Any(o => o.CustomerId == c.Id))
                    .ToListAsync();
                
                logger.LogInformation("👥 Tìm thấy {Count} customers có orders", customersWithOrders.Count);
                
                int updatedCount = 0;
                int totalCount = customersWithOrders.Count;
                
                // Tính LT_Real cho từng customer
                foreach (var customer in customersWithOrders)
                {
                    try
                    {
                        // Lấy tất cả orders của customer, sắp xếp theo thời gian
                        var customerOrders = await dbContext.Orders
                            .Where(o => o.CustomerId == customer.Id)
                            .OrderBy(o => o.InsertedAt)
                            .ToListAsync();
                        
                        if (customerOrders.Count == 0) continue;
                        
                        // Lấy tất cả order items
                        var orderIds = customerOrders.Select(o => o.Id).ToList();
                        var allOrderItems = await dbContext.OrderItems
                            .Where(oi => orderIds.Contains(oi.OrderId))
                            .ToListAsync();
                        
                        var orderItemsByOrderId = allOrderItems
                            .GroupBy(oi => oi.OrderId)
                            .ToDictionary(g => g.Key, g => g.ToList());
                        
                        // Đếm số lần mua thuộc combo
                        int ltReal = 0;
                        foreach (var order in customerOrders)
                        {
                            if (order.Status != 3) continue; // Chỉ tính orders có status = 3
                            
                            if (orderItemsByOrderId.TryGetValue(order.Id, out var orderItems))
                            {
                                // Kiểm tra order có thỏa mãn combo không
                                bool satisfiesAnyCombo = false;
                                if (ltCombos != null && ltCombos.Any() && orderItems.Count > 0)
                                {
                                    var productQuantities = orderItems
                                        .Where(oi => !string.IsNullOrEmpty(oi.ProductId))
                                        .GroupBy(oi => new { ProductId = oi.ProductId!, VariationId = oi.VariationId ?? string.Empty })
                                        .ToDictionary(g => g.Key, g => g.Count());
                                    
                                    foreach (var combo in ltCombos)
                                    {
                                        bool satisfiesCombo = true;
                                        foreach (var comboProduct in combo.Products)
                                        {
                                            if (string.IsNullOrEmpty(comboProduct.ProductId)) continue;
                                            
                                            if (!string.IsNullOrEmpty(comboProduct.VariationId))
                                            {
                                                var key = new { ProductId = comboProduct.ProductId, VariationId = comboProduct.VariationId };
                                                if (!productQuantities.TryGetValue(key, out var quantity) || quantity < comboProduct.MinQuantity)
                                                {
                                                    satisfiesCombo = false;
                                                    break;
                                                }
                                            }
                                            else
                                            {
                                                var totalQuantity = productQuantities
                                                    .Where(kv => kv.Key.ProductId == comboProduct.ProductId)
                                                    .Sum(kv => kv.Value);
                                                if (totalQuantity < comboProduct.MinQuantity)
                                                {
                                                    satisfiesCombo = false;
                                                    break;
                                                }
                                            }
                                        }
                                        if (satisfiesCombo)
                                        {
                                            satisfiesAnyCombo = true;
                                            break;
                                        }
                                    }
                                }
                                
                                if (satisfiesAnyCombo)
                                {
                                    ltReal++;
                                }
                            }
                        }
                        
                        // Cập nhật LT_Real
                        customer.LtReal = ltReal;
                        updatedCount++;
                        
                        if (updatedCount % 100 == 0)
                        {
                            await dbContext.SaveChangesAsync();
                            logger.LogInformation("⏳ Đã xử lý {Updated}/{Total} customers...", updatedCount, totalCount);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "⚠️ Không thể tính LT_Real cho customer {CustomerId}: {Message}", customer.Id, ex.Message);
                    }
                }
                
                await dbContext.SaveChangesAsync();
                logger.LogInformation("✅ Hoàn thành tính LT_Real cho {Updated}/{Total} customers", updatedCount, totalCount);
            }
            else
            {
                logger.LogInformation("ℹ️ Đã có LT_Real trong database, bỏ qua tính toán tự động");
            }
        }
        catch (Exception ex)
        {
            var logger = app.Services.GetRequiredService<ILogger<Program>>();
            logger.LogWarning(ex, "⚠️ Không thể tính LT_Real tự động khi khởi động: {Message}", ex.Message);
        }
    });
}

app.Run();
