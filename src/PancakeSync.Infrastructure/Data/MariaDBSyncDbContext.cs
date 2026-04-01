using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities.MariaDB;

namespace PancakeSync.Infrastructure.Data;

/// <summary>
/// DbContext cho MariaDB database
/// </summary>
public class MariaDBSyncDbContext : DbContext
{
    private readonly DatabaseConfig _dbConfig;

    public MariaDBSyncDbContext(DbContextOptions<MariaDBSyncDbContext> options, DatabaseConfig dbConfig)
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
    public DbSet<Combo> Combos { get; set; }
    public DbSet<Combo1_2> Combo1_2s { get; set; }
    public DbSet<ProductSubstitution> ProductSubstitutions { get; set; }
    public DbSet<AuditLog> AuditLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Order
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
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
            entity.HasIndex(e => e.ShopId);
            entity.HasIndex(e => e.OrderCode);
            
            entity.HasOne(e => e.Customer)
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);
            
            entity.HasOne(e => e.Creator)
                .WithMany()
                .HasForeignKey(e => e.CreatorId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure OrderStatusHistory
        modelBuilder.Entity<OrderStatusHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd(); // Auto-increment
            
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.NewStatus);
            entity.HasIndex(e => e.UpdatedAt);
            
            entity.HasOne(e => e.Order)
                .WithMany(o => o.OrderStatusHistories)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure OrderItem
        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedNever();
            
            entity.Property(e => e.RetailPrice)
                .HasPrecision(18, 4);
            entity.Property(e => e.TotalDiscount)
                .HasPrecision(18, 4);
            
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.VariationId);
            
            entity.HasOne(e => e.Order)
                .WithMany(o => o.OrderItems)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
            
            entity.HasOne(e => e.Variation)
                .WithMany()
                .HasForeignKey(e => e.VariationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure Customer
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.FbId);
            entity.HasIndex(e => e.ShopId);
            
            entity.HasMany(e => e.PhoneNumbers)
                .WithOne(p => p.Customer)
                .HasForeignKey(p => p.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure CustomerPhoneNumber
        modelBuilder.Entity<CustomerPhoneNumber>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();
            
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.PhoneNumber);
        });

        // Configure PosUser
        modelBuilder.Entity<PosUser>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.FbId);
            entity.HasIndex(e => e.Email);
        });

        // Configure Product
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.ShopId);
            entity.HasIndex(e => e.DisplayId);
            
            entity.HasMany(e => e.Variations)
                .WithOne(v => v.Product)
                .HasForeignKey(v => v.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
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

        // Configure Combo
        modelBuilder.Entity<Combo>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();
            
            entity.Property(e => e.UnitPrice)
                .HasPrecision(18, 4);
            entity.Property(e => e.Amount)
                .HasPrecision(18, 4);
            entity.Property(e => e.ComboPrice)
                .HasPrecision(18, 4);
            
            entity.HasIndex(e => e.ComboName);
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.VariationId);
            
            entity.HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
            
            entity.HasOne(e => e.Variation)
                .WithMany()
                .HasForeignKey(e => e.VariationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure Combo1_2
        modelBuilder.Entity<Combo1_2>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();
            
            entity.Property(e => e.UnitPrice)
                .HasPrecision(18, 4);
            entity.Property(e => e.Amount)
                .HasPrecision(18, 4);
            entity.Property(e => e.ComboPrice)
                .HasPrecision(18, 4);
            
            entity.HasIndex(e => e.ComboName);
            entity.HasIndex(e => e.ProductId);
            entity.HasIndex(e => e.VariationId);
            
            entity.HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
            
            entity.HasOne(e => e.Variation)
                .WithMany()
                .HasForeignKey(e => e.VariationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure ProductSubstitution (cấu trúc mới: nhóm thuốc thay thế)
        modelBuilder.Entity<ProductSubstitution>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();
            
            entity.Property(e => e.GroupId)
                .HasColumnType("bigint");
            entity.Property(e => e.GroupName)
                .HasColumnType("varchar(255)");
            entity.Property(e => e.ProductId)
                .HasColumnType("varchar(64)");
            entity.Property(e => e.VariationId)
                .HasColumnType("varchar(64)");
            
            entity.HasIndex(e => e.GroupId);
            entity.HasIndex(e => e.GroupName);
            entity.HasIndex(e => new { e.ProductId, e.VariationId });
            entity.HasIndex(e => new { e.GroupId, e.ProductId, e.VariationId });
        });

        // Configure AuditLog
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();
            
            entity.HasIndex(e => e.Action);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.Resource);
            entity.HasIndex(e => e.IpAddress);
        });
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Configuration được set từ DbContextFactory, không cần config ở đây
        base.OnConfiguring(optionsBuilder);
    }
}

