using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await db.Products
            .Where(p => p.IsActive)
            .Select(p => new { p.Id, p.Name, p.PricePerKg })
            .ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProductRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || req.PricePerKg <= 0)
            return BadRequest("Tên và giá không hợp lệ.");

        var product = new Product { Name = req.Name, PricePerKg = req.PricePerKg };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetAll), new { id = product.Id },
            new { product.Id, product.Name, product.PricePerKg });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] CreateProductRequest req)
    {
        var product = await db.Products.FindAsync(id);
        if (product is null) return NotFound();

        product.Name = req.Name;
        product.PricePerKg = req.PricePerKg;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await db.Products.FindAsync(id);
        if (product is null) return NotFound();

        product.IsActive = false;
        await db.SaveChangesAsync();
        return NoContent();
    }
}

public record CreateProductRequest(string Name, decimal PricePerKg);
