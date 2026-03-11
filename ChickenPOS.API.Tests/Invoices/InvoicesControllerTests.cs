using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;

namespace ChickenPOS.API.Tests.Invoices;

public class InvoicesControllerTests
{
    [Fact]
    public async Task CreateInvoice_SnapshotsProductData()
    {
        var factory = CreateFactory();
        var client = factory.CreateClient();

        // Seed a product
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = new Product { Name = "Đùi gà", PricePerKg = 85000m };
            db.Products.Add(product);
            await db.SaveChangesAsync();
        }

        // Create invoice
        var body = new
        {
            items = new[] { new { productId = 1, weight = 1.250m } },
            note = (string?)null
        };
        var response = await client.PostAsJsonAsync("/api/invoices", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<InvoiceResultDto>();
        Assert.NotNull(created);
        Assert.Single(created.Items);
        Assert.Equal("Đùi gà", created.Items[0].ProductName);  // snapshot
        Assert.Equal(85000m, created.Items[0].PricePerKg);      // snapshot
        Assert.Equal(1.250m, created.Items[0].Weight);
        Assert.Equal(106250m, created.Items[0].Subtotal);        // 1.250 * 85000
        Assert.Equal(106250m, created.TotalAmount);

        factory.Dispose();
        client.Dispose();
    }

    [Fact]
    public async Task GetInvoices_FiltersByDateRange()
    {
        var factory = CreateFactory();
        var client = factory.CreateClient();

        // Seed product
        int productId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var product = new Product { Name = "Cánh gà", PricePerKg = 75000m };
            db.Products.Add(product);
            await db.SaveChangesAsync();
            productId = product.Id;
        }

        // Create invoice via POST
        var today = DateTime.UtcNow.Date;
        var body = new { items = new[] { new { productId, weight = 0.5m } }, note = (string?)null };
        await client.PostAsJsonAsync("/api/invoices", body);

        // Query today's invoices
        var from = today.ToString("yyyy-MM-dd");
        var to   = today.ToString("yyyy-MM-dd");
        var listResponse = await client.GetAsync($"/api/invoices?from={from}&to={to}");
        listResponse.EnsureSuccessStatusCode();
        var invoices = await listResponse.Content.ReadFromJsonAsync<List<InvoiceResultDto>>();
        Assert.NotNull(invoices);
        Assert.NotEmpty(invoices);

        factory.Dispose();
        client.Dispose();
    }

    private static WebApplicationFactory<Program> CreateFactory()
    {
        var dbName = "TestDb_Invoices_" + Guid.NewGuid();
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Remove DbContextOptions for AppDbContext
                var descriptor = services.FirstOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null)
                    services.Remove(descriptor);

                // Remove EntityFrameworkCore service descriptors to avoid provider conflicts
                var efServices = services.Where(
                    d => d.ServiceType.FullName?.Contains("EntityFrameworkCore") == true).ToList();
                foreach (var svc in efServices)
                    services.Remove(svc);

                // Register InMemory database
                services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase(dbName));
            });
        });
    }

    private record InvoiceResultDto(int Id, DateTime CreatedAt, decimal TotalAmount, string? Note, List<ItemDto> Items);
    private record ItemDto(int Id, string ProductName, decimal PricePerKg, decimal Weight, decimal Subtotal);
}
