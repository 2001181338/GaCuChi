using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;
using ChickenPOS.API.Services;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InvoicesController(AppDbContext db, IInventoryService inventoryService) : ControllerBase
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static DateTime VietnamDayStartUtc(DateTime vietnamDate) =>
        vietnamDate.Date.Subtract(VietnamOffset);

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var query = db.Invoices.Include(i => i.Items).AsQueryable();
        if (from.HasValue) query = query.Where(i => i.CreatedAt >= VietnamDayStartUtc(from.Value));
        if (to.HasValue)   query = query.Where(i => i.CreatedAt < VietnamDayStartUtc(to.Value.AddDays(1)));
        var invoices = await query.OrderByDescending(i => i.CreatedAt).ToListAsync();
        return Ok(invoices.Select(MapToDto));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var invoice = await db.Invoices.Include(i => i.Items).FirstOrDefaultAsync(i => i.Id == id);
        if (invoice is null) return NotFound();
        return Ok(MapToDto(invoice));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInvoiceRequest req)
    {
        if (req.Items is null || req.Items.Length == 0)
            return BadRequest("Cần ít nhất một mặt hàng.");

        var invoice = new Invoice { Note = req.Note };

        foreach (var item in req.Items)
        {
            var product = await db.Products.FindAsync(item.ProductId);
            if (product is null) return BadRequest($"Sản phẩm {item.ProductId} không tồn tại.");

            var subtotal = Math.Round(item.Weight * product.PricePerKg, 2);
            invoice.Items.Add(new InvoiceItem
            {
                ProductId   = product.Id,
                ProductName = product.Name,
                PricePerKg  = product.PricePerKg,
                Weight      = item.Weight,
                Subtotal    = subtotal
            });
        }

        invoice.TotalAmount = invoice.Items.Sum(i => i.Subtotal);
        db.Invoices.Add(invoice);

        // Use an explicit transaction so the invoice gets its Id before we
        // create inventory transaction rows (which reference the invoice Id).
        await using var tx = await db.Database.BeginTransactionAsync();

        await db.SaveChangesAsync();  // invoice.Id is now populated by the DB

        await inventoryService.DeductSaleAsync(invoice.Id, invoice.Items);
        await db.SaveChangesAsync();  // commits inventory changes

        await tx.CommitAsync();

        return CreatedAtAction(nameof(GetById), new { id = invoice.Id }, MapToDto(invoice));
    }

    private static object MapToDto(Invoice inv) => new
    {
        inv.Id,
        inv.CreatedAt,
        inv.TotalAmount,
        inv.Note,
        Items = inv.Items.Select(i => new
        {
            i.Id,
            i.ProductName,
            i.PricePerKg,
            i.Weight,
            i.Subtotal
        }).ToList()
    };
}

public record CreateInvoiceRequest(InvoiceItemRequest[] Items, string? Note);
public record InvoiceItemRequest(int ProductId, decimal Weight);
