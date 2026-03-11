using ChickenPOS.API.Services;

namespace ChickenPOS.API.Tests.Print;

public class EscPosBuilderTests
{
    private static readonly EscPosReceipt SampleReceipt = new(
        ShopName: "CỬA HÀNG GÀ TƯƠI",
        Phone: "0901 234 567",
        Address: "123 Nguyễn Văn A",
        InvoiceNumber: 42,
        CreatedAt: new DateTime(2026, 3, 10, 14, 35, 0),
        Items: [
            new("Đùi gà", 1.250m, 85000m, 106250m),
            new("Cánh gà", 0.800m, 75000m, 60000m)
        ],
        TotalAmount: 166250m
    );

    [Fact]
    public void Build_StartsWithEscAt()
    {
        var bytes = EscPosBuilder.Build(SampleReceipt);
        // ESC @ = 0x1B, 0x40
        Assert.Equal(0x1B, bytes[0]);
        Assert.Equal(0x40, bytes[1]);
    }

    [Fact]
    public void Build_ContainsShopName()
    {
        var bytes = EscPosBuilder.Build(SampleReceipt);
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("CỬA HÀNG GÀ TƯƠI", text);
    }

    [Fact]
    public void Build_ContainsProductName()
    {
        var bytes = EscPosBuilder.Build(SampleReceipt);
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("Đùi gà", text);
    }

    [Fact]
    public void Build_ContainsTotal()
    {
        var bytes = EscPosBuilder.Build(SampleReceipt);
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("166", text); // partial match for total amount
    }
}
