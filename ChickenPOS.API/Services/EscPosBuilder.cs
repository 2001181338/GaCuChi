using System.Text;
using ChickenPOS.API.Models;

namespace ChickenPOS.API.Services;

/// <summary>Receipt data passed to EscPosBuilder.</summary>
public record EscPosReceipt(
    string ShopName,
    string Phone,
    string Address,
    int InvoiceNumber,
    DateTime CreatedAt,
    IReadOnlyList<EscPosItem> Items,
    decimal TotalAmount);

/// <summary>Single line item on the receipt.</summary>
public record EscPosItem(string ProductName, decimal Weight, decimal PricePerKg, decimal Subtotal);

/// <summary>
/// Builds an ESC/POS byte array for a K80 (80mm) thermal printer receipt.
/// </summary>
public static class EscPosBuilder
{
    // ESC/POS commands
    private static readonly byte[] EscAt        = [0x1B, 0x40];           // Initialize
    private static readonly byte[] EscAlignLeft  = [0x1B, 0x61, 0x00];    // Left align
    private static readonly byte[] EscAlignCenter= [0x1B, 0x61, 0x01];    // Center align
    private static readonly byte[] EscBoldOn     = [0x1B, 0x45, 0x01];    // Bold on
    private static readonly byte[] EscBoldOff    = [0x1B, 0x45, 0x00];    // Bold off
    private static readonly byte[] EscDoubleOn   = [0x1D, 0x21, 0x11];    // Double width+height
    private static readonly byte[] EscDoubleOff  = [0x1D, 0x21, 0x00];    // Normal size
    private static readonly byte[] PartialCut    = [0x1D, 0x56, 0x42];    // GS V 66 — partial cut
    private static readonly byte[] LineFeed      = [0x0A];

    private const int PrintWidth = 42; // characters for 80mm paper

    public static byte[] Build(EscPosReceipt receipt)
    {
        var enc = new UTF8Encoding(false);   // UTF-8 without BOM
        using var ms = new MemoryStream();

        void Write(byte[] b) => ms.Write(b);
        void WriteText(string s) => ms.Write(enc.GetBytes(s));
        void WriteLine(string s = "") { WriteText(s); Write(LineFeed); }
        void Separator() => WriteLine(new string('-', PrintWidth));

        // Init
        Write(EscAt);

        // Shop header — center + bold
        Write(EscAlignCenter);
        Write(EscBoldOn);
        Write(EscDoubleOn);
        WriteLine(receipt.ShopName);
        Write(EscDoubleOff);
        Write(EscBoldOff);
        WriteLine($"ĐT: {receipt.Phone}");
        WriteLine(receipt.Address);

        // Invoice info
        Write(EscAlignLeft);
        Separator();
        WriteLine($"HÓA ĐƠN #{receipt.InvoiceNumber:D4}");
        WriteLine(receipt.CreatedAt.ToString("dd/MM/yyyy  HH:mm"));
        Separator();

        // Line items
        foreach (var item in receipt.Items)
        {
            WriteLine(item.ProductName);
            var detail = $"  {item.Weight:0.000} kg x {item.PricePerKg:#,##0}";
            var subtotalStr = item.Subtotal.ToString("#,##0");
            var padding = PrintWidth - detail.Length - subtotalStr.Length;
            WriteLine(detail + new string(' ', Math.Max(1, padding)) + subtotalStr);
        }

        // Total
        Separator();
        Write(EscAlignCenter);
        Write(EscBoldOn);
        Write(EscDoubleOn);
        WriteText("TỔNG CỘNG: ");
        WriteText(receipt.TotalAmount.ToString("#,##0") + "đ");
        Write(LineFeed);
        Write(EscDoubleOff);
        Write(EscBoldOff);
        Separator();

        // Thank you
        WriteLine("Cảm ơn quý khách!");
        WriteLine("Hẹn gặp lại!");
        Write(LineFeed);
        Write(LineFeed);
        Write(LineFeed);

        // Cut
        Write(PartialCut);

        return ms.ToArray();
    }
}
