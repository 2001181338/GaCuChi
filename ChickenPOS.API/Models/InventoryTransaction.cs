namespace ChickenPOS.API.Models;

public class InventoryTransaction
{
    public int Id { get; init; }
    public int ProductId { get; set; }
    public InventoryTransactionType Type { get; set; }
    public decimal QuantityKg { get; set; }
    public decimal? CostPerKg { get; set; }
    public string? Note { get; set; }
    public int? ReferenceId { get; set; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    // Navigation
    public Product? Product { get; set; }
}
