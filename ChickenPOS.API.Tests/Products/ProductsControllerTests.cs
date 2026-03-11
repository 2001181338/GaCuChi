using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ChickenPOS.API.Data;

namespace ChickenPOS.API.Tests.Products;

public class ProductsControllerTests : IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _factory;
    private HttpClient _client = null!;
    private readonly string _dbName = "TestDb_Products_" + Guid.NewGuid();

    public ProductsControllerTests()
    {
        _factory = new WebApplicationFactory<Program>();
    }

    public async Task InitializeAsync()
    {
        _client = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Remove real SQL Server registration
                var descriptor = services.FirstOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                // Remove any database provider registrations to avoid conflicts
                var providerDescriptors = services.Where(
                    d => d.ServiceType.FullName?.Contains("EntityFrameworkCore") == true).ToList();
                foreach (var desc in providerDescriptors)
                {
                    services.Remove(desc);
                }

                // Add InMemory DB with fixed name for test lifecycle
                services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase(_dbName));
            });
        }).CreateClient();

        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task GetProducts_ReturnsEmptyList_Initially()
    {
        var response = await _client.GetAsync("/api/products");
        response.EnsureSuccessStatusCode();
        var products = await response.Content.ReadFromJsonAsync<List<ProductDto>>();
        Assert.NotNull(products);
        Assert.Empty(products);
    }

    [Fact]
    public async Task CreateProduct_ReturnsCreatedProduct()
    {
        var dto = new { Name = "Đùi gà", PricePerKg = 85000m };
        var response = await _client.PostAsJsonAsync("/api/products", dto);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(created);
        Assert.Equal("Đùi gà", created.Name);
        Assert.Equal(85000m, created.PricePerKg);
    }

    [Fact]
    public async Task UpdateProduct_UpdatesName()
    {
        // Create first
        var createResponse = await _client.PostAsJsonAsync("/api/products", new { Name = "Cánh gà", PricePerKg = 75000m });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var product = await createResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(product);

        // Update
        var updateResponse = await _client.PutAsJsonAsync($"/api/products/{product.Id}",
            new { Name = "Cánh gà tươi", PricePerKg = 78000m });
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        // Verify update
        var getResponse = await _client.GetAsync("/api/products");
        var products = await getResponse.Content.ReadFromJsonAsync<List<ProductDto>>();
        var updated = products?.FirstOrDefault(p => p.Id == product.Id);
        Assert.NotNull(updated);
        Assert.Equal("Cánh gà tươi", updated.Name);
        Assert.Equal(78000m, updated.PricePerKg);
    }

    [Fact]
    public async Task DeleteProduct_SoftDeletes()
    {
        // Create
        var createResponse = await _client.PostAsJsonAsync("/api/products", new { Name = "Chân gà", PricePerKg = 45000m });
        var product = await createResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(product);

        // Delete
        var deleteResponse = await _client.DeleteAsync($"/api/products/{product.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // Should not appear in list
        var listResponse = await _client.GetAsync("/api/products");
        var products = await listResponse.Content.ReadFromJsonAsync<List<ProductDto>>();
        Assert.DoesNotContain(products!, p => p.Id == product.Id);
    }

    private record ProductDto(int Id, string Name, decimal PricePerKg);
}
