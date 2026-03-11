using Microsoft.EntityFrameworkCore;
using ChickenPOS.API.Models;

namespace ChickenPOS.API.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(100).IsRequired();
            e.Property(p => p.PricePerKg).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Invoice>(e =>
        {
            e.Property(i => i.TotalAmount).HasPrecision(18, 2);
            e.Property(i => i.Note).HasMaxLength(200);
        });

        modelBuilder.Entity<InvoiceItem>(e =>
        {
            e.Property(i => i.ProductName).HasMaxLength(100).IsRequired();
            e.Property(i => i.PricePerKg).HasPrecision(18, 2);
            e.Property(i => i.Weight).HasPrecision(10, 3);
            e.Property(i => i.Subtotal).HasPrecision(18, 2);
            e.HasOne(i => i.Invoice)
             .WithMany(inv => inv.Items)
             .HasForeignKey(i => i.InvoiceId);
            e.HasOne(i => i.Product)
             .WithMany()
             .HasForeignKey(i => i.ProductId);
        });

        modelBuilder.Entity<Inventory>(e =>
        {
            e.Property(i => i.CurrentStockKg).HasPrecision(10, 3).HasDefaultValue(0m);
            e.Property(i => i.UpdatedAt).IsRequired();
            e.HasIndex(i => i.ProductId).IsUnique();
            e.HasOne(i => i.Product)
             .WithMany()
             .HasForeignKey(i => i.ProductId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryTransaction>(e =>
        {
            e.Property(t => t.QuantityKg).HasPrecision(10, 3);
            e.Property(t => t.CostPerKg).HasPrecision(18, 2);
            e.Property(t => t.Note).HasMaxLength(200);
            e.Property(t => t.CreatedAt).IsRequired();
            e.HasOne(t => t.Product)
             .WithMany()
             .HasForeignKey(t => t.ProductId)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
