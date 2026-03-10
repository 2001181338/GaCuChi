# POS Cửa Hàng Gà — Design Spec

**Date:** 2026-03-10
**Status:** Approved

---

## Overview

A locally-hosted web-based POS system for a small chicken shop. Sells products by weight (kg). Reads live weight from an electronic scale via RS232 serial port. Prints receipts to a K80 thermal printer using ESC/POS. All UI text in Vietnamese. No user authentication required.

---

## Architecture

**Blazor WebAssembly + .NET 9 Web API + SQL Server**

```
[Blazor WASM] <--HTTP/SignalR--> [.NET 9 API] <--SQL--> [SQL Server LocalDB]
                                      |
                         [Scale BackgroundService] <--RS232-- [Electronic Scale]
                                      |
                         [PrintService] --ESC/POS--> [K80 Printer]
```

### Components

| Component | Technology | Responsibility |
|-----------|-----------|----------------|
| Blazor WASM Client | .NET 9 Blazor WebAssembly | All UI pages in Vietnamese |
| Web API | .NET 9 ASP.NET Core | REST endpoints, SignalR hub |
| ScaleBackgroundService | IHostedService + SerialPort | Continuous RS232 read, broadcast via SignalR |
| ScaleHub | ASP.NET Core SignalR | Real-time weight push to connected clients |
| PrintService | System.Drawing.Printing / RawPrint | ESC/POS command builder, Windows raw print |
| Database | SQL Server LocalDB/Express | Persistent storage |

---

## Database Schema

### Products
```sql
CREATE TABLE Products (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    Name        NVARCHAR(100) NOT NULL,
    PricePerKg  DECIMAL(18,2) NOT NULL,
    IsActive    BIT NOT NULL DEFAULT 1
);
```

### Invoices
```sql
CREATE TABLE Invoices (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    CreatedAt    DATETIME2 NOT NULL DEFAULT GETDATE(),
    TotalAmount  DECIMAL(18,2) NOT NULL,
    Note         NVARCHAR(200) NULL
);
```

### InvoiceItems
```sql
CREATE TABLE InvoiceItems (
    Id           INT IDENTITY(1,1) PRIMARY KEY,
    InvoiceId    INT NOT NULL REFERENCES Invoices(Id),
    ProductId    INT NOT NULL REFERENCES Products(Id),
    ProductName  NVARCHAR(100) NOT NULL,  -- snapshot at time of sale
    PricePerKg   DECIMAL(18,2) NOT NULL,  -- snapshot at time of sale
    Weight       DECIMAL(10,3) NOT NULL,
    Subtotal     DECIMAL(18,2) NOT NULL
);
```

> `ProductName` and `PricePerKg` are snapshotted on `InvoiceItems` so historical invoices remain accurate even if product prices change later.

---

## API Endpoints

### Products
- `GET    /api/products` — list all active products
- `POST   /api/products` — create product
- `PUT    /api/products/{id}` — update product
- `DELETE /api/products/{id}` — soft-delete (set IsActive = 0)

### Invoices
- `GET  /api/invoices?from={date}&to={date}` — list invoices filtered by date range
- `GET  /api/invoices/{id}` — get invoice with items
- `POST /api/invoices` — create and save invoice (body: items array with productId, weight)

### Print
- `POST /api/print/{invoiceId}` — build ESC/POS and send to configured Windows printer

### Scale (SignalR)
- Hub endpoint: `/hubs/scale`
- Server pushes method: `ReceiveWeight(decimal weight)`
- Client connects on billing page load, disconnects on page leave

### Config
- `GET /api/config/scale` — returns current COM port and baud rate
- `PUT /api/config/scale` — update COM port and baud rate (stored in appsettings.json or DB)

---

## Scale Service

**Format:** Scale sends `1.250\r\n` (decimal number, kg, newline-terminated)

**ScaleBackgroundService flow:**
1. Start on API startup
2. Open `SerialPort` with configured COM port and baud rate (default: 9600)
3. Read lines continuously with `ReadLineAsync` loop
4. Parse: `decimal.TryParse(line.Trim(), out decimal weight)`
5. Broadcast: `await _hub.Clients.All.SendAsync("ReceiveWeight", weight)`
6. On exception: log, close port, wait 3s, retry
7. Graceful stop on `CancellationToken` cancellation

**Blazor client:**
- `HubConnection` built in `BanHang.razor`
- Subscribe to `ReceiveWeight` → update `currentWeight` state variable
- Display: large red number showing live kg

---

## Print Service (ESC/POS)

**ESC/POS receipt structure:**
1. `ESC @` — initialize printer
2. Center + bold: shop name
3. Center: phone, address
4. Separator line (`---`)
5. Invoice number and datetime
6. Separator line
7. For each item: product name, then `{weight} kg x {price} = {subtotal}`
8. Separator line
9. Large: `TỔNG CỘNG: {total}đ`
10. Separator line
11. Center: thank-you message
12. `GS V 66` — partial cut

**Delivery:** Use `System.Drawing.Printing.PrintDocument` with `RawPrinterHelper` (P/Invoke `WritePrinter`) to send raw bytes bypassing Windows GDI rendering.

---

## Project Structure

```
ChickenPOS/
├── ChickenPOS.API/
│   ├── Controllers/
│   │   ├── ProductsController.cs
│   │   ├── InvoicesController.cs
│   │   ├── PrintController.cs
│   │   └── ConfigController.cs
│   ├── Hubs/
│   │   └── ScaleHub.cs
│   ├── Services/
│   │   ├── ScaleBackgroundService.cs
│   │   └── PrintService.cs
│   ├── Models/
│   │   ├── Product.cs
│   │   ├── Invoice.cs
│   │   └── InvoiceItem.cs
│   ├── Data/
│   │   ├── AppDbContext.cs
│   │   └── Migrations/
│   ├── appsettings.json
│   └── Program.cs
│
└── ChickenPOS.Client/
    ├── Pages/
    │   ├── BanHang.razor          (billing screen)
    │   ├── SanPham.razor          (product management)
    │   ├── LichSu.razor           (invoice history)
    │   └── CaiDat.razor           (settings: COM port, printer name)
    ├── Components/
    │   ├── DanhSachSanPham.razor  (product button grid)
    │   └── BangHoaDon.razor       (current order table)
    ├── Services/
    │   ├── ApiService.cs          (HTTP calls to API)
    │   └── ScaleHubService.cs     (SignalR connection wrapper)
    ├── wwwroot/
    └── Program.cs
```

---

## UI Pages (Vietnamese)

| Page | Route | Description |
|------|-------|-------------|
| Bán hàng | `/` | Main billing screen — product buttons, live scale, current order, print |
| Sản phẩm | `/san-pham` | Add/edit/delete products and prices |
| Lịch sử | `/lich-su` | View past invoices, filter by date |
| Cài đặt | `/cai-dat` | COM port, baud rate, printer name configuration |

### Billing Screen Layout
- **Left panel:** Product buttons (grid), live scale weight display, "Thêm vào đơn" button
- **Right panel:** Current order table (product, kg, unit price, subtotal), total, "Hủy đơn" and "In hóa đơn" buttons

---

## Receipt Sample

```
================================
      CỬA HÀNG GÀ TƯƠI
       ĐT: 0901 234 567
================================
HÓA ĐƠN #0042
10/03/2026  14:35
--------------------------------
Đùi gà
  1.250 kg x 85.000    106.250
Cánh gà
  0.800 kg x 75.000     60.000
Chân gà
  0.500 kg x 45.000     22.500
--------------------------------
TỔNG CỘNG:            188.750đ
================================
      Cảm ơn quý khách!
        Hẹn gặp lại!
================================
```

---

## Non-Goals (out of scope)

- User authentication / roles
- Multi-branch / network deployment
- Barcode scanning
- Customer management / loyalty points
- Inventory tracking
- Payment integration (card, QR)
