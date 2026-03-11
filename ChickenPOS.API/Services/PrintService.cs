using ChickenPOS.API.Data;
using Microsoft.EntityFrameworkCore;

namespace ChickenPOS.API.Services;

public class PrintService(AppDbContext db, IConfiguration config)
{
    public async Task PrintInvoiceAsync(int invoiceId)
    {
        var invoice = await db.Invoices
            .Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == invoiceId)
            ?? throw new KeyNotFoundException($"Invoice {invoiceId} not found.");

        var shopName = config["Shop:Name"] ?? "CỬA HÀNG GÀ TƯƠI";
        var phone    = config["Shop:Phone"] ?? "";
        var address  = config["Shop:Address"] ?? "";
        var printer  = config["Printing:PrinterName"] ?? "POS-80";

        var receipt = new EscPosReceipt(
            ShopName:      shopName,
            Phone:         phone,
            Address:       address,
            InvoiceNumber: invoice.Id,
            CreatedAt:     invoice.CreatedAt,
            Items:         invoice.Items
                .Select(i => new EscPosItem(i.ProductName, i.Weight, i.PricePerKg, i.Subtotal))
                .ToList(),
            TotalAmount: invoice.TotalAmount);

        var bytes = EscPosBuilder.Build(receipt);
        RawPrinterHelper.SendBytesToPrinter(printer, bytes);
    }
}
