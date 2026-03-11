using System.Net.Http.Json;

namespace ChickenPOS.Client.Services;

public class ApiService(HttpClient http)
{
    // Products
    public Task<List<ProductDto>?> GetProductsAsync() =>
        http.GetFromJsonAsync<List<ProductDto>>("api/products");

    public Task<HttpResponseMessage> CreateProductAsync(string name, decimal pricePerKg) =>
        http.PostAsJsonAsync("api/products", new { Name = name, PricePerKg = pricePerKg });

    public Task<HttpResponseMessage> UpdateProductAsync(int id, string name, decimal pricePerKg) =>
        http.PutAsJsonAsync($"api/products/{id}", new { Name = name, PricePerKg = pricePerKg });

    public Task<HttpResponseMessage> DeleteProductAsync(int id) =>
        http.DeleteAsync($"api/products/{id}");

    // Invoices
    public Task<List<InvoiceResultDto>?> GetInvoicesAsync(DateTime from, DateTime to) =>
        http.GetFromJsonAsync<List<InvoiceResultDto>>(
            $"api/invoices?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");

    public Task<InvoiceResultDto?> GetInvoiceAsync(int id) =>
        http.GetFromJsonAsync<InvoiceResultDto>($"api/invoices/{id}");

    public Task<HttpResponseMessage> CreateInvoiceAsync(CreateInvoiceRequest req) =>
        http.PostAsJsonAsync("api/invoices", req);

    // Print
    public Task<HttpResponseMessage> PrintInvoiceAsync(int invoiceId) =>
        http.PostAsJsonAsync($"api/print/{invoiceId}", new { });
}

// DTOs used by the client
public record ProductDto(int Id, string Name, decimal PricePerKg);

public record InvoiceResultDto(int Id, DateTime CreatedAt, decimal TotalAmount, string? Note, List<InvoiceItemDto> Items);

public record InvoiceItemDto(int Id, string ProductName, decimal PricePerKg, decimal Weight, decimal Subtotal);

public record CreateInvoiceRequest(InvoiceItemRequest[] Items, string? Note = null);

public record InvoiceItemRequest(int ProductId, decimal Weight);
