namespace ChickenPOS.API.Models;

public class Invoice
{
    public int Id { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public decimal TotalAmount { get; set; }
    public string? Note { get; set; }
    public List<InvoiceItem> Items { get; set; } = [];
}
