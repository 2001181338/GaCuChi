using Microsoft.EntityFrameworkCore;
using ChickenPOS.API.Models;

namespace ChickenPOS.API.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();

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
    }
}
