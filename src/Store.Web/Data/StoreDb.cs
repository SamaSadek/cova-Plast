using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Store.Web.Features.Cart;
using Store.Web.Features.Catalog;
using Store.Web.Features.Content;
using Store.Web.Features.Orders;
using Store.Web.Features.Notifications;
using Store.Web.Features.Shipping;

namespace Store.Web.Data;

public sealed class StoreDb(DbContextOptions<StoreDb> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> Variants => Set<ProductVariant>();
    public DbSet<ProductImage> Images => Set<ProductImage>();
    public DbSet<StoreContent> ContentRevisions => Set<StoreContent>();
    public DbSet<ShippingZone> ShippingZones => Set<ShippingZone>();
    public DbSet<NationwideDelivery> NationwideDelivery => Set<NationwideDelivery>();
    public DbSet<GuestCart> Carts => Set<GuestCart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<AdminAuditLog> AdminAuditLog => Set<AdminAuditLog>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<Product>().HasIndex(p => p.Slug).IsUnique();
        model.Entity<StoreContent>().HasData(StoreContent.Initial);
        model.Entity<ProductVariant>().ToTable("ProductVariants", table =>
        {
            table.HasCheckConstraint("StockValid", """ "Reserved" >= 0 AND "OnHand" >= "Reserved" """);
            table.HasCheckConstraint("PriceValid", """ "Price" BETWEEN 0 AND 1000000000 """);
        }).HasIndex(v => v.Sku).IsUnique();
        model.Entity<ProductImage>().ToTable("ProductImages");
        model.Entity<ShippingZone>().ToTable(table =>
            table.HasCheckConstraint("ShippingFeeValid", """ "Fee" BETWEEN 0 AND 1000000000 """));
        model.Entity<NationwideDelivery>().ToTable(table => table.HasCheckConstraint("NationwideDeliveryValid",
            """ "Id" = 1 AND "Fee" BETWEEN 0 AND 1000000000 """));
        model.Entity<NationwideDelivery>().HasData(new NationwideDelivery { Fee = 10000 });
        model.Entity<GuestCart>().HasIndex(c => c.ExpiresAt);
        model.Entity<GuestCart>().HasMany(c => c.Items).WithOne().HasForeignKey(i => i.CartId);
        model.Entity<CartItem>().HasKey(i => new { i.CartId, i.VariantId });
        model.Entity<CartItem>().ToTable(table =>
            table.HasCheckConstraint("CartQuantityValid", """ "Quantity" BETWEEN 1 AND 99 """));
        model.Entity<Order>().HasIndex(o => o.Number).IsUnique();
        model.Entity<Order>().HasIndex(o => o.RequestKey).IsUnique();
        model.Entity<Order>().HasIndex(o => new { o.CreatedAt, o.Id });
        model.Entity<Order>().ToTable(table => table.HasCheckConstraint("OrderTotalValid",
            """ "Subtotal" >= 0 AND "Shipping" >= 0 AND "Total" = "Subtotal" + "Shipping" AND "Currency" = 'EGP' """));
        model.Entity<OrderItem>().HasOne<ProductVariant>().WithMany().HasForeignKey(i => i.VariantId)
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<OrderItem>().ToTable(table => table.HasCheckConstraint("LineTotalValid",
            """ "Quantity" BETWEEN 1 AND 99 AND "UnitPrice" >= 0 AND "LineTotal" = "UnitPrice" * "Quantity" """));
        model.Entity<OutboxMessage>().HasOne<Order>().WithMany().HasForeignKey(m => m.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        model.Entity<OutboxMessage>().HasIndex(m => m.DeduplicationKey).IsUnique();
        model.Entity<OutboxMessage>().HasIndex(m => new { m.NextAttempt, m.Id }).HasFilter(""" "SentAt" IS NULL """);
    }
}
