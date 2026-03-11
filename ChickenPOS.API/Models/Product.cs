namespace ChickenPOS.API.Models;

public class Product
{
    public int Id { get; init; }
    public string Name { get; set; } = string.Empty;
    public decimal PricePerKg { get; set; }
    public bool IsActive { get; set; } = true;
}
