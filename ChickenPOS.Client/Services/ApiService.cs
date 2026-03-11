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

    // Inventory
    public Task<List<InventoryDto>?> GetInventoryAsync() =>
        http.GetFromJsonAsync<List<InventoryDto>>("api/inventory");

    public Task<HttpResponseMessage> StockInAsync(int productId, decimal quantityKg, decimal? costPerKg, string? note) =>
        http.PostAsJsonAsync("api/inventory/stock-in", new { productId, quantityKg, costPerKg, note });

    public Task<PagedResult<InventoryTransactionDto>?> GetInventoryTransactionsAsync(
        int page = 1, int pageSize = 50, int? productId = null,
        DateTime? from = null, DateTime? to = null)
    {
        var url = $"api/inventory/transactions?page={page}&pageSize={pageSize}";
        if (productId.HasValue) url += $"&productId={productId}";
        if (from.HasValue)      url += $"&from={from.Value:yyyy-MM-dd}";
        if (to.HasValue)        url += $"&to={to.Value:yyyy-MM-dd}";
        return http.GetFromJsonAsync<PagedResult<InventoryTransactionDto>>(url);
    }

    public Task<HttpResponseMessage> UpdateInventoryTransactionAsync(int id, decimal quantityKg, decimal? costPerKg, string? note) =>
        http.PutAsJsonAsync($"api/inventory/transactions/{id}", new { quantityKg, costPerKg, note });

    public Task<List<TodaySummaryItemDto>?> GetTodaySummaryAsync() =>
        http.GetFromJsonAsync<List<TodaySummaryItemDto>>("api/inventory/today-summary");
}

// DTOs used by the client
public record ProductDto(int Id, string Name, decimal PricePerKg);
public record InventoryDto(int ProductId, string ProductName, decimal CurrentStockKg, DateTime UpdatedAt);
public record InventoryTransactionDto(int Id, int ProductId, string ProductName, string Type, decimal QuantityKg, decimal? CostPerKg, string? Note, int? ReferenceId, DateTime CreatedAt);
public record TodaySummaryItemDto(int ProductId, string ProductName, decimal TotalKgSold, decimal PricePerKg);
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize, int TotalPages);

public record InvoiceResultDto(int Id, DateTime CreatedAt, decimal TotalAmount, string? Note, List<InvoiceItemDto> Items);

public record InvoiceItemDto(int Id, string ProductName, decimal PricePerKg, decimal Weight, decimal Subtotal);

public record CreateInvoiceRequest(InvoiceItemRequest[] Items, string? Note = null);

public record InvoiceItemRequest(int ProductId, decimal Weight);
