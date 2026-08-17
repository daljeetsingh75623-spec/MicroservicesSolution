using OrderService.Models;
using Microsoft.EntityFrameworkCore;

namespace OrderService.Data;

public class OrderDbContext : DbContext
{
    public OrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }

    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.HasKey(o => o.OrderId);
            entity.Property(o => o.OrderId).HasColumnName("order_id");
            entity.Property(o => o.UserId).HasColumnName("user_id");
            entity.Property(o => o.OrderStatus).HasColumnName("order_status").IsRequired().HasMaxLength(30);
            entity.Property(o => o.CreatedAt).HasColumnName("created_at");
            entity.ToTable(t => t.HasCheckConstraint("chk_order_status", "order_status IN ('CREATED','CONFIRMED','CANCELLED')"));

            entity.HasMany(o => o.Items)
                .WithOne(i => i.Order)
                .HasForeignKey(i => i.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("order_items");
            entity.HasKey(i => i.OrderItemId);
            entity.Property(i => i.OrderItemId).HasColumnName("order_item_id");
            entity.Property(i => i.OrderId).HasColumnName("order_id");
            entity.Property(i => i.ProductId).HasColumnName("product_id");
            entity.Property(i => i.Quantity).HasColumnName("quantity");
            entity.ToTable(t => t.HasCheckConstraint("chk_quantity_positive", "quantity > 0"));
        });
    }
}
