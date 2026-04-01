using Microsoft.EntityFrameworkCore;
using PancakeSync.Core.Configuration;
using PancakeSync.Core.Entities;

namespace PancakeSync.Infrastructure.Data;

/// <summary>
/// DbContext cho sync database
/// </summary>
public class SyncDbContext : DbContext
{
    private readonly DatabaseConfig _dbConfig;

    public SyncDbContext(DbContextOptions<SyncDbContext> options, DatabaseConfig dbConfig)
        : base(options)
    {
        _dbConfig = dbConfig;
    }

    // Schema mới - Simple
    public DbSet<User> Users { get; set; }
    public DbSet<CustomerSimple> CustomersSimple { get; set; }
    public DbSet<Channel> Channels { get; set; }
    public DbSet<Page> Pages { get; set; }
    public DbSet<ProductSimple> ProductsSimple { get; set; }
    public DbSet<OrderSimple> OrdersSimple { get; set; }
    public DbSet<OrderItemSimple> OrderItemsSimple { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<ShippingSimple> ShippingSimple { get; set; }
    public DbSet<OrderStatusHistorySimple> OrderStatusHistoriesSimple { get; set; }
    public DbSet<Conversation> Conversations { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<TagSimple> TagsSimple { get; set; }
    public DbSet<OrderTagSimple> OrderTagsSimple { get; set; }
    public DbSet<CustomerTagSimple> CustomerTagsSimple { get; set; }
    public DbSet<SyncLog> SyncLogs { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ============================================
        // Configure Simple Schema Entities
        // ============================================

        // Configure User
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PancakeUserId).IsUnique();
            entity.Property(e => e.FullName).HasColumnType("varchar(150)");
        });

        // Configure CustomerSimple
        modelBuilder.Entity<CustomerSimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PancakeCusId).IsUnique();
            entity.HasIndex(e => e.Phone);
            entity.HasIndex(e => e.FacebookId);
            entity.Property(e => e.FullName).HasColumnType("varchar(150)");
            entity.Property(e => e.Address).HasColumnType("varchar(255)");
        });

        // Configure Channel
        modelBuilder.Entity<Channel>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Code).IsUnique();
            entity.Property(e => e.Name).HasColumnType("varchar(100)");
        });

        // Configure Page
        modelBuilder.Entity<Page>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PancakePageId).IsUnique();
            entity.Property(e => e.Name).HasColumnType("varchar(150)");
            entity.HasOne(e => e.Channel)
                .WithMany()
                .HasForeignKey(e => e.ChannelId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure ProductSimple
        modelBuilder.Entity<ProductSimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PancakeProductId).IsUnique();
            entity.HasIndex(e => e.Sku);
            entity.Property(e => e.Name).HasColumnType("varchar(255)");
            entity.Property(e => e.Price).HasPrecision(18, 2);
        });

        // Configure OrderSimple
        modelBuilder.Entity<OrderSimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PancakeOrderId).IsUnique();
            entity.HasIndex(e => e.OrderCode);
            entity.Property(e => e.TotalAmount).HasPrecision(18, 2);
            entity.Property(e => e.ShippingFee).HasPrecision(18, 2);
            entity.Property(e => e.Discount).HasPrecision(18, 2);
            entity.Property(e => e.CodAmount).HasPrecision(18, 2);

            entity.HasOne(e => e.Customer)
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.Page)
                .WithMany()
                .HasForeignKey(e => e.PageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.Channel)
                .WithMany()
                .HasForeignKey(e => e.ChannelId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure OrderItemSimple
        modelBuilder.Entity<OrderItemSimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.ProductId);
            entity.Property(e => e.Price).HasPrecision(18, 2);
            entity.Property(e => e.Total).HasPrecision(18, 2);

            entity.HasOne(e => e.Order)
                .WithMany(o => o.OrderItems)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure Payment
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OrderId);
            entity.Property(e => e.Amount).HasPrecision(18, 2);

            entity.HasOne(e => e.Order)
                .WithMany(o => o.Payments)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure ShippingSimple
        modelBuilder.Entity<ShippingSimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OrderId).IsUnique(); // 1-1 relationship
            entity.Property(e => e.ReceiverName).HasColumnType("varchar(150)");
            entity.Property(e => e.ReceiverAddress).HasColumnType("varchar(255)");

            entity.HasOne(e => e.Order)
                .WithOne(o => o.Shipping)
                .HasForeignKey<ShippingSimple>(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure OrderStatusHistorySimple
        modelBuilder.Entity<OrderStatusHistorySimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.OrderId);
            entity.HasIndex(e => e.ChangedBy);

            entity.HasOne(e => e.Order)
                .WithMany(o => o.OrderStatusHistories)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ChangedByUser)
                .WithMany()
                .HasForeignKey(e => e.ChangedBy)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure Conversation
        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PancakeConversationId).IsUnique();
            entity.HasIndex(e => e.CustomerId);
            entity.HasIndex(e => e.PageId);
            entity.HasIndex(e => e.ChannelId);

            entity.HasOne(e => e.Customer)
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.Page)
                .WithMany()
                .HasForeignKey(e => e.PageId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.Channel)
                .WithMany()
                .HasForeignKey(e => e.ChannelId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Configure Message
        modelBuilder.Entity<Message>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ConversationId);
            entity.HasIndex(e => e.SenderId);

            entity.HasOne(e => e.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(e => e.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure TagSimple
        modelBuilder.Entity<TagSimple>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.Property(e => e.Name).HasColumnType("varchar(100)");
        });

        // Configure OrderTagSimple (Many-to-Many)
        modelBuilder.Entity<OrderTagSimple>(entity =>
        {
            entity.HasKey(e => new { e.OrderId, e.TagId });

            entity.HasOne(e => e.Order)
                .WithMany(o => o.OrderTags)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Tag)
                .WithMany()
                .HasForeignKey(e => e.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure CustomerTagSimple (Many-to-Many)
        modelBuilder.Entity<CustomerTagSimple>(entity =>
        {
            entity.HasKey(e => new { e.CustomerId, e.TagId });

            entity.HasOne(e => e.Customer)
                .WithMany(c => c.CustomerTags)
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Tag)
                .WithMany()
                .HasForeignKey(e => e.TagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure SyncLog
        modelBuilder.Entity<SyncLog>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.SyncName);
        });
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            if (_dbConfig.Provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
            {
                optionsBuilder.UseNpgsql(_dbConfig.ConnectionString);
            }
            else if (_dbConfig.Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                optionsBuilder.UseSqlServer(_dbConfig.ConnectionString);
            }
            else
            {
                throw new NotSupportedException($"Database provider '{_dbConfig.Provider}' is not supported");
            }
        }
    }
}

