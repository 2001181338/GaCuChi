using Microsoft.EntityFrameworkCore;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;

namespace ChickenPOS.API.Services;

public class InventoryService(AppDbContext db) : IInventoryService
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static DateTime ToVietnamDate(DateTime utc) =>
        utc.Add(VietnamOffset).Date;

    private static DateTime VietnamDayStartUtc(DateTime vietnamDate) =>
        vietnamDate.Subtract(VietnamOffset);


    public async Task<StockInResponse> StockInAsync(StockInRequest request)
    {
        var product = await db.Products.FindAsync(request.ProductId)
            ?? throw new ArgumentException("Sản phẩm không tồn tại.");

        var inventory = await db.Inventories.FirstOrDefaultAsync(i => i.ProductId == request.ProductId);
        if (inventory is null)
        {
            inventory = new Inventory { ProductId = request.ProductId, CurrentStockKg = 0, UpdatedAt = DateTime.UtcNow };
            db.Inventories.Add(inventory);
        }

        inventory.CurrentStockKg += request.QuantityKg;
        inventory.UpdatedAt = DateTime.UtcNow;

        db.InventoryTransactions.Add(new InventoryTransaction
        {
            ProductId  = request.ProductId,
            Type       = InventoryTransactionType.StockIn,
            QuantityKg = request.QuantityKg,
            CostPerKg  = request.CostPerKg,
            Note       = request.Note
        });

        await db.SaveChangesAsync();

        return new StockInResponse(product.Id, product.Name, inventory.CurrentStockKg, request.QuantityKg, DateTime.UtcNow);
    }

    // Called from InvoicesController — does NOT call SaveChangesAsync.
    // Caller commits all changes atomically together with the invoice.
    public async Task DeductSaleAsync(int invoiceId, IEnumerable<InvoiceItem> items)
    {
        foreach (var item in items)
        {
            var inventory = await db.Inventories.FirstOrDefaultAsync(i => i.ProductId == item.ProductId);
            if (inventory is null)
            {
                inventory = new Inventory
                {
                    ProductId      = item.ProductId,
                    CurrentStockKg = -item.Weight,
                    UpdatedAt      = DateTime.UtcNow
                };
                db.Inventories.Add(inventory);
            }
            else
            {
                inventory.CurrentStockKg -= item.Weight;
                inventory.UpdatedAt       = DateTime.UtcNow;
            }

            db.InventoryTransactions.Add(new InventoryTransaction
            {
                ProductId   = item.ProductId,
                Type        = InventoryTransactionType.Sale,
                QuantityKg  = -item.Weight,
                ReferenceId = invoiceId
            });
        }
    }

    public async Task<List<InventoryDto>> GetAllStockAsync() =>
        await db.Inventories
            .Include(i => i.Product)
            .OrderBy(i => i.Product!.Name)
            .Select(i => new InventoryDto(i.ProductId, i.Product!.Name, i.CurrentStockKg, i.UpdatedAt))
            .ToListAsync();

    public async Task<InventoryTransactionDto?> UpdateTransactionAsync(int id, UpdateTransactionRequest request)
    {
        var transaction = await db.InventoryTransactions
            .Include(t => t.Product)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (transaction is null) return null;

        // Adjust inventory balance by the quantity delta
        var delta = request.QuantityKg - transaction.QuantityKg;
        if (delta != 0)
        {
            var inventory = await db.Inventories.FirstOrDefaultAsync(i => i.ProductId == transaction.ProductId);
            if (inventory is not null)
            {
                inventory.CurrentStockKg += delta;
                inventory.UpdatedAt       = DateTime.UtcNow;
            }
        }

        transaction.QuantityKg = request.QuantityKg;
        transaction.CostPerKg  = request.CostPerKg;
        transaction.Note       = request.Note;

        await db.SaveChangesAsync();

        return new InventoryTransactionDto(
            transaction.Id,
            transaction.ProductId,
            transaction.Product!.Name,
            transaction.Type == InventoryTransactionType.StockIn ? "Nhập kho"
                : transaction.Type == InventoryTransactionType.Sale ? "Bán hàng"
                : "Điều chỉnh",
            transaction.QuantityKg,
            transaction.CostPerKg,
            transaction.Note,
            transaction.ReferenceId,
            transaction.CreatedAt);
    }

    public async Task<PagedResult<InventoryTransactionDto>> GetTransactionHistoryAsync(int page, int pageSize, int? productId, DateTime? from, DateTime? to)
    {
        page     = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = db.InventoryTransactions.Include(t => t.Product).AsQueryable();

        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);

        if (from.HasValue)
            query = query.Where(t => t.CreatedAt >= VietnamDayStartUtc(from.Value.Date));

        if (to.HasValue)
            query = query.Where(t => t.CreatedAt < VietnamDayStartUtc(to.Value.Date.AddDays(1)));

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new InventoryTransactionDto(
                t.Id,
                t.ProductId,
                t.Product!.Name,
                t.Type == InventoryTransactionType.StockIn ? "Nhập kho"
                    : t.Type == InventoryTransactionType.Sale ? "Bán hàng"
                    : "Điều chỉnh",
                t.QuantityKg,
                t.CostPerKg,
                t.Note,
                t.ReferenceId,
                t.CreatedAt))
            .ToListAsync();

        return new PagedResult<InventoryTransactionDto>(
            items, total, page, pageSize,
            (int)Math.Ceiling((double)total / pageSize));
    }

    public async Task<List<TodaySummaryItemDto>> GetTodaySummaryAsync()
    {
        var todayVn  = ToVietnamDate(DateTime.UtcNow);
        var today    = VietnamDayStartUtc(todayVn);
        var tomorrow = VietnamDayStartUtc(todayVn.AddDays(1));

        var grouped = await db.InventoryTransactions
            .Where(t => t.Type == InventoryTransactionType.Sale
                     && t.CreatedAt >= today
                     && t.CreatedAt < tomorrow)
            .GroupBy(t => t.ProductId)
            .Select(g => new { ProductId = g.Key, TotalKgSold = g.Sum(t => -t.QuantityKg) })
            .ToListAsync();

        var productIds = grouped.Select(g => g.ProductId).ToList();
        var products   = await db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p);

        return grouped
            .Select(g => new TodaySummaryItemDto(
                g.ProductId,
                products.GetValueOrDefault(g.ProductId)?.Name ?? "Unknown",
                g.TotalKgSold,
                products.GetValueOrDefault(g.ProductId)?.PricePerKg ?? 0))
            .OrderBy(s => s.ProductName)
            .ToList();
    }
}
