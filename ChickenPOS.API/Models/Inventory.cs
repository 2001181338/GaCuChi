namespace ChickenPOS.API.Models;

public class Inventory
{
    public int Id { get; init; }
    public int ProductId { get; set; }
    public decimal CurrentStockKg { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public Product? Product { get; set; }
}
