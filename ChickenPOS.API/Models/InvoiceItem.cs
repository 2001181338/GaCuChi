namespace ChickenPOS.API.Models;

public class InvoiceItem
{
    public int Id { get; init; }
    public int InvoiceId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;  // snapshot at time of sale
    public decimal PricePerKg { get; set; }  // snapshot at time of sale
    public decimal Weight { get; set; }
    public decimal Subtotal { get; set; }

    // Navigation
    public Invoice? Invoice { get; set; }
    public Product? Product { get; set; }
}
