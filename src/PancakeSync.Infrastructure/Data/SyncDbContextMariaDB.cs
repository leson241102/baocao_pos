using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities.MariaDB;
using Pomelo.EntityFrameworkCore.MySql.Infrastructure;

namespace PancakeSync.Infrastructure.Data;

/// <summary>
/// DbContext cho MariaDB database
/// </summary>
public class SyncDbContextMariaDB : DbContext
{
    private readonly DatabaseConfig _dbConfig;

    public SyncDbContextMariaDB(DbContextOptions<SyncDbContextMariaDB> options, DatabaseConfig dbConfig)
        : base(options)
    {
        _dbConfig = dbConfig;
    }

    // MariaDB Schema
    public DbSet<PosUser> PosUsers { get; set; }
    public DbSet<Customer> Customers { get; set; }
    public DbSet<CustomerPhoneNumber> CustomerPhoneNumbers { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<ProductVariation> ProductVariations { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderItem> OrderItems { get; set; }
    public DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Order
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("bigint(20) unsigned")
                .ValueGeneratedNever(); // Không auto-increment, lấy từ POS
            
            entity.Property(e => e.TotalPrice)
                .HasPrecision(18, 4);
            entity.Property(e => e.ShippingFee)
                .HasPrecision(18, 4);
            entity.Property(e => e.Cod)
                .HasPrecision(18, 4);
            entity.Property(e => e.Prepaid)
                .HasPrecision(18, 4);
            entity.Property(e => e.MoneyToCollect)
                .HasPrecision(18, 4);
            entity.Property(e => e.TotalDiscount)
                .HasPrecision(18, 4);
            entity.Property(e => e.Tax)
                .HasPrecision(18, 4);
            
            entity.HasIndex(e => e.CreatorId);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.InsertedAt);
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.OrderCode);
        });

        // Configure OrderStatusHistory
        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("bigint(20) unsigned")
                .ValueGeneratedOnAdd(); // Auto-increment
            
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.NewStatus);
            entity.HasIndex(e => e.UpdatedAt);
        });

        // Configure OrderItem
        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("bigint(20) unsigned")
                .ValueGeneratedNever();
            
            entity.Property(e => e.RetailPrice)
                .HasPrecision(18, 4);
            entity.Property(e => e.TotalDiscount)
                .HasPrecision(18, 4);
            
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.VariationId);
        });

        // Configure Customer
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.FbId);
            entity.HasIndex(e => e.ShopId);
        });

        // Configure PosUser
        modelBuilder.Entity<PosUser>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.FbId);
        });

        // Configure Product
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.ShopId);
        });

        // Configure ProductVariation
        modelBuilder.Entity<ProductVariation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.Property(e => e.RetailPrice)
                .HasPrecision(18, 4);
            
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.ShopId);
        });

        // Configure CustomerPhoneNumber
        modelBuilder.Entity<CustomerPhoneNumber>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("bigint(20) unsigned")
                .ValueGeneratedOnAdd();
            
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.PhoneNumber);
        });
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseMySql(
                _dbConfig.ConnectionString,
                ServerVersion.AutoDetect(_dbConfig.ConnectionString),
                options => options.SchemaBehavior(MySqlSchemaBehavior.Ignore));
        }
    }
}

