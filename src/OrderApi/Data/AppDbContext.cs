using Microsoft.EntityFrameworkCore;
using OrderApi.Models;

namespace OrderApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Customer>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.HasIndex(x => x.Email).IsUnique();
        });

        b.Entity<Product>(e =>
        {
            e.Property(x => x.Sku).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.HasIndex(x => x.Sku).IsUnique();
        });

        b.Entity<Order>(e =>
        {
            e.Ignore(x => x.Total);
            e.HasIndex(x => new { x.CustomerId, x.Status });
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<OrderLine>(e => e.Property(x => x.UnitPrice).HasPrecision(18, 2));

        // Seed data so the API is usable right after startup
        b.Entity<Customer>().HasData(
            new Customer { Id = 1, Name = "Acme Retail", Email = "buyer@acme.test", CreditLimit = 5000m },
            new Customer { Id = 2, Name = "Green Farm Co", Email = "orders@greenfarm.test", CreditLimit = 1200m });

        b.Entity<Product>().HasData(
            new Product { Id = 1, Sku = "FEED-25", Name = "Animal feed 25kg", UnitPrice = 18.50m },
            new Product { Id = 2, Sku = "FEED-50", Name = "Animal feed 50kg", UnitPrice = 34.00m },
            new Product { Id = 3, Sku = "VIT-01", Name = "Vitamin premix 1kg", UnitPrice = 9.75m });
    }
}
