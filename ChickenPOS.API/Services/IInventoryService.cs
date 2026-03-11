using ChickenPOS.API.Models;

namespace ChickenPOS.API.Services;

public interface IInventoryService
{
    Task<StockInResponse> StockInAsync(StockInRequest request);
    Task DeductSaleAsync(int invoiceId, IEnumerable<InvoiceItem> items);
    Task<List<InventoryDto>> GetAllStockAsync();
    Task<PagedResult<InventoryTransactionDto>> GetTransactionHistoryAsync(int page, int pageSize, int? productId, DateTime? from, DateTime? to);
    Task<InventoryTransactionDto?> UpdateTransactionAsync(int id, UpdateTransactionRequest request);
    Task<List<TodaySummaryItemDto>> GetTodaySummaryAsync();
}

public record StockInRequest(int ProductId, decimal QuantityKg, decimal? CostPerKg, string? Note);
public record StockInResponse(int ProductId, string ProductName, decimal NewStockKg, decimal QuantityAdded, DateTime TransactionAt);
public record InventoryDto(int ProductId, string ProductName, decimal CurrentStockKg, DateTime UpdatedAt);
public record InventoryTransactionDto(int Id, int ProductId, string ProductName, string Type, decimal QuantityKg, decimal? CostPerKg, string? Note, int? ReferenceId, DateTime CreatedAt);
public record UpdateTransactionRequest(decimal QuantityKg, decimal? CostPerKg, string? Note);
public record TodaySummaryItemDto(int ProductId, string ProductName, decimal TotalKgSold, decimal PricePerKg);
public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize, int TotalPages);
