# POS Cửa Hàng Gà — Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a locally-hosted web POS system for a chicken shop that reads live weight from an RS232 scale, calculates prices by kg, and prints ESC/POS receipts in Vietnamese.

**Architecture:** Blazor WebAssembly client calls a .NET 9 Web API. A BackgroundService reads the serial port continuously and broadcasts weight via SignalR. Invoices are persisted in SQL Server via EF Core. A PrintService sends raw ESC/POS bytes to a Windows printer.

**Tech Stack:** .NET 9, ASP.NET Core Web API, Blazor WebAssembly, Entity Framework Core, SQL Server LocalDB, SignalR, xUnit, Moq, Microsoft.AspNetCore.SignalR.Client

**Spec:** `docs/superpowers/specs/2026-03-10-chicken-pos-design.md`

---

## Chunk 1: Foundation — Solution, Database, Products API

### File Map

| File | Responsibility |
|------|---------------|
| `ChickenPOS.API/Models/Product.cs` | Product entity |
| `ChickenPOS.API/Models/Invoice.cs` | Invoice entity |
| `ChickenPOS.API/Models/InvoiceItem.cs` | InvoiceItem entity |
| `ChickenPOS.API/Data/AppDbContext.cs` | EF Core DbContext |
| `ChickenPOS.API/Controllers/ProductsController.cs` | Products CRUD endpoints |
| `ChickenPOS.API/Program.cs` | DI setup, middleware, CORS, SignalR |
| `ChickenPOS.API.Tests/Products/ProductsControllerTests.cs` | xUnit integration tests for products |

---

### Task 1: Create Solution and Projects

**Files:**
- Create: `ChickenPOS.sln`
- Create: `ChickenPOS.API/ChickenPOS.API.csproj`
- Create: `ChickenPOS.Client/ChickenPOS.Client.csproj`
- Create: `ChickenPOS.API.Tests/ChickenPOS.API.Tests.csproj`

- [ ] **Step 1: Create solution and projects**

```bash
cd ~/source/chicken-pos
dotnet new sln -n ChickenPOS
dotnet new webapi -n ChickenPOS.API -f net9.0 --no-openapi
dotnet new blazorwasm -n ChickenPOS.Client -f net9.0
dotnet new xunit -n ChickenPOS.API.Tests -f net9.0
dotnet sln add ChickenPOS.API/ChickenPOS.API.csproj
dotnet sln add ChickenPOS.Client/ChickenPOS.Client.csproj
dotnet sln add ChickenPOS.API.Tests/ChickenPOS.API.Tests.csproj
```

- [ ] **Step 2: Add NuGet packages to API**

```bash
cd ChickenPOS.API
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Tools
dotnet add package Microsoft.AspNetCore.SignalR
```

- [ ] **Step 3: Add NuGet packages to Tests**

```bash
cd ../ChickenPOS.API.Tests
dotnet add package Microsoft.AspNetCore.Mvc.Testing
dotnet add package Microsoft.EntityFrameworkCore.InMemory
dotnet add reference ../ChickenPOS.API/ChickenPOS.API.csproj
```

- [ ] **Step 4: Add SignalR client to Blazor**

```bash
cd ../ChickenPOS.Client
dotnet add package Microsoft.AspNetCore.SignalR.Client
```

- [ ] **Step 5: Verify solution builds**

```bash
cd ~/source/chicken-pos
dotnet build
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 6: Commit**

```bash
git add .
git commit -m "chore: initialize solution with API, Blazor WASM, and test projects"
```

---

### Task 2: Entity Models

**Files:**
- Create: `ChickenPOS.API/Models/Product.cs`
- Create: `ChickenPOS.API/Models/Invoice.cs`
- Create: `ChickenPOS.API/Models/InvoiceItem.cs`

- [ ] **Step 1: Create Product model**

```csharp
// ChickenPOS.API/Models/Product.cs
namespace ChickenPOS.API.Models;

public class Product
{
    public int Id { get; init; }
    public string Name { get; set; } = string.Empty;
    public decimal PricePerKg { get; set; }
    public bool IsActive { get; set; } = true;
}
```

- [ ] **Step 2: Create Invoice model**

```csharp
// ChickenPOS.API/Models/Invoice.cs
namespace ChickenPOS.API.Models;

public class Invoice
{
    public int Id { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public decimal TotalAmount { get; set; }
    public string? Note { get; set; }
    public List<InvoiceItem> Items { get; init; } = [];
}
```

- [ ] **Step 3: Create InvoiceItem model**

```csharp
// ChickenPOS.API/Models/InvoiceItem.cs
namespace ChickenPOS.API.Models;

public class InvoiceItem
{
    public int Id { get; init; }
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public string ProductName { get; set; } = string.Empty;  // snapshot
    public decimal PricePerKg { get; set; }                  // snapshot
    public decimal Weight { get; set; }
    public decimal Subtotal { get; set; }
}
```

- [ ] **Step 4: Build to confirm no errors**

```bash
cd ~/source/chicken-pos
dotnet build ChickenPOS.API
```

Expected: `Build succeeded.`

- [ ] **Step 5: Commit**

```bash
git add ChickenPOS.API/Models/
git commit -m "feat: add Product, Invoice, InvoiceItem entity models"
```

---

### Task 3: AppDbContext and Database Migration

**Files:**
- Create: `ChickenPOS.API/Data/AppDbContext.cs`
- Modify: `ChickenPOS.API/appsettings.json`
- Modify: `ChickenPOS.API/Program.cs`

- [ ] **Step 1: Create AppDbContext**

```csharp
// ChickenPOS.API/Data/AppDbContext.cs
using ChickenPOS.API.Models;
using Microsoft.EntityFrameworkCore;

namespace ChickenPOS.API.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(100).IsRequired();
            e.Property(p => p.PricePerKg).HasPrecision(18, 2);
        });

        modelBuilder.Entity<Invoice>(e =>
        {
            e.Property(i => i.TotalAmount).HasPrecision(18, 2);
            e.Property(i => i.Note).HasMaxLength(200);
        });

        modelBuilder.Entity<InvoiceItem>(e =>
        {
            e.Property(ii => ii.ProductName).HasMaxLength(100).IsRequired();
            e.Property(ii => ii.PricePerKg).HasPrecision(18, 2);
            e.Property(ii => ii.Weight).HasPrecision(10, 3);
            e.Property(ii => ii.Subtotal).HasPrecision(18, 2);
        });
    }
}
```

- [ ] **Step 2: Add connection string to appsettings.json**

Replace the existing `appsettings.json` content with:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=ChickenPOS;Trusted_Connection=true;"
  },
  "Scale": {
    "PortName": "COM3",
    "BaudRate": 9600
  },
  "Printing": {
    "PrinterName": "POS-80"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

- [ ] **Step 3: Register DbContext and CORS in Program.cs**

Replace the generated `Program.cs` with:

```csharp
// ChickenPOS.API/Program.cs
using ChickenPOS.API.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers();
builder.Services.AddSignalR();

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins("http://localhost:5001", "https://localhost:7001")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials()));

var app = builder.Build();

app.UseCors();
app.MapControllers();

app.Run();

public partial class Program { }  // needed for WebApplicationFactory in tests
```

- [ ] **Step 4: Create and apply migration**

```bash
cd ~/source/chicken-pos/ChickenPOS.API
dotnet ef migrations add InitialCreate
dotnet ef database update
```

Expected: `Done. To undo this action, use 'ef migrations remove'` then `Done.`

- [ ] **Step 5: Commit**

```bash
cd ~/source/chicken-pos
git add ChickenPOS.API/
git commit -m "feat: add AppDbContext, connection string, EF Core migration"
```

---

### Task 4: Products Controller (TDD)

**Files:**
- Create: `ChickenPOS.API/Controllers/ProductsController.cs`
- Create: `ChickenPOS.API.Tests/Products/ProductsControllerTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// ChickenPOS.API.Tests/Products/ProductsControllerTests.cs
using System.Net;
using System.Net.Http.Json;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChickenPOS.API.Tests.Products;

public class ProductsControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ProductsControllerTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d =>
                    d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null) services.Remove(descriptor);
                services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase("TestDb_Products"));
            })).CreateClient();
    }

    [Fact]
    public async Task GetProducts_ReturnsEmptyList_WhenNoProducts()
    {
        var response = await _client.GetAsync("/api/products");
        response.EnsureSuccessStatusCode();
        var products = await response.Content.ReadFromJsonAsync<List<Product>>();
        Assert.NotNull(products);
        Assert.Empty(products);
    }

    [Fact]
    public async Task CreateProduct_ReturnsCreatedProduct()
    {
        var newProduct = new { Name = "Đùi gà", PricePerKg = 85000m };
        var response = await _client.PostAsJsonAsync("/api/products", newProduct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await response.Content.ReadFromJsonAsync<Product>();
        Assert.NotNull(product);
        Assert.Equal("Đùi gà", product.Name);
        Assert.Equal(85000m, product.PricePerKg);
    }

    [Fact]
    public async Task UpdateProduct_ReturnsUpdatedProduct()
    {
        // Arrange: create first
        var created = await _client.PostAsJsonAsync("/api/products",
            new { Name = "Cánh gà", PricePerKg = 75000m });
        var product = await created.Content.ReadFromJsonAsync<Product>();

        // Act: update price
        var response = await _client.PutAsJsonAsync($"/api/products/{product!.Id}",
            new { Name = "Cánh gà", PricePerKg = 80000m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<Product>();
        Assert.Equal(80000m, updated!.PricePerKg);
    }

    [Fact]
    public async Task DeleteProduct_SoftDeletes()
    {
        var created = await _client.PostAsJsonAsync("/api/products",
            new { Name = "Chân gà", PricePerKg = 45000m });
        var product = await created.Content.ReadFromJsonAsync<Product>();

        var deleteResponse = await _client.DeleteAsync($"/api/products/{product!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // Should not appear in list
        var listResponse = await _client.GetAsync("/api/products");
        var products = await listResponse.Content.ReadFromJsonAsync<List<Product>>();
        Assert.DoesNotContain(products!, p => p.Id == product.Id);
    }
}
```

- [ ] **Step 2: Run tests — expect failure (controller not created yet)**

```bash
cd ~/source/chicken-pos
dotnet test ChickenPOS.API.Tests --filter "ProductsControllerTests"
```

Expected: FAIL — `404 Not Found` or compile errors

- [ ] **Step 3: Create ProductsController**

```csharp
// ChickenPOS.API/Controllers/ProductsController.cs
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await db.Products.Where(p => p.IsActive).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProductRequest request)
    {
        var product = new Product { Name = request.Name, PricePerKg = request.PricePerKg };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetAll), new { id = product.Id }, product);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] CreateProductRequest request)
    {
        var product = await db.Products.FindAsync(id);
        if (product is null) return NotFound();
        product.Name = request.Name;
        product.PricePerKg = request.PricePerKg;
        await db.SaveChangesAsync();
        return Ok(product);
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
```

- [ ] **Step 4: Run tests — expect all pass**

```bash
dotnet test ChickenPOS.API.Tests --filter "ProductsControllerTests"
```

Expected: `Passed! - 4 test(s)`

- [ ] **Step 5: Commit**

```bash
git add ChickenPOS.API/Controllers/ProductsController.cs ChickenPOS.API.Tests/
git commit -m "feat: add Products CRUD API with integration tests"
```

---

## Chunk 2: Invoices API + Scale Service + SignalR

### File Map

| File | Responsibility |
|------|---------------|
| `ChickenPOS.API/Controllers/InvoicesController.cs` | Create invoice, list by date |
| `ChickenPOS.API/Controllers/ConfigController.cs` | Get/set scale COM port config |
| `ChickenPOS.API/Hubs/ScaleHub.cs` | SignalR hub for weight broadcast |
| `ChickenPOS.API/Services/ScaleBackgroundService.cs` | Reads RS232, pushes to hub |
| `ChickenPOS.API.Tests/Invoices/InvoicesControllerTests.cs` | Invoice API tests |

---

### Task 5: Invoices Controller (TDD)

**Files:**
- Create: `ChickenPOS.API/Controllers/InvoicesController.cs`
- Create: `ChickenPOS.API.Tests/Invoices/InvoicesControllerTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
// ChickenPOS.API.Tests/Invoices/InvoicesControllerTests.cs
using System.Net;
using System.Net.Http.Json;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ChickenPOS.API.Tests.Invoices;

public class InvoicesControllerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;

    public InvoicesControllerTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d =>
                    d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null) services.Remove(descriptor);
                services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase("TestDb_Invoices"));
            }));
        _client = _factory.CreateClient();
    }

    private async Task<int> SeedProductAsync(string name, decimal pricePerKg)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var product = new Product { Name = name, PricePerKg = pricePerKg };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product.Id;
    }

    [Fact]
    public async Task CreateInvoice_ReturnsSavedInvoice()
    {
        var productId = await SeedProductAsync("Đùi gà", 85000m);

        var request = new
        {
            Items = new[] { new { ProductId = productId, Weight = 1.250m } }
        };

        var response = await _client.PostAsJsonAsync("/api/invoices", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var invoice = await response.Content.ReadFromJsonAsync<Invoice>();
        Assert.NotNull(invoice);
        Assert.Equal(106250m, invoice.TotalAmount);         // 1.250 * 85000
        Assert.Single(invoice.Items);
        Assert.Equal("Đùi gà", invoice.Items[0].ProductName);
        Assert.Equal(1.250m, invoice.Items[0].Weight);
    }

    [Fact]
    public async Task GetInvoices_FiltersbyDateRange()
    {
        var productId = await SeedProductAsync("Cánh gà", 75000m);
        await _client.PostAsJsonAsync("/api/invoices",
            new { Items = new[] { new { ProductId = productId, Weight = 0.5m } } });

        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var response = await _client.GetAsync($"/api/invoices?from={today}&to={today}");
        response.EnsureSuccessStatusCode();
        var invoices = await response.Content.ReadFromJsonAsync<List<Invoice>>();
        Assert.NotEmpty(invoices!);
    }
}
```

- [ ] **Step 2: Run tests — expect failure**

```bash
dotnet test ChickenPOS.API.Tests --filter "InvoicesControllerTests"
```

Expected: FAIL

- [ ] **Step 3: Create InvoicesController**

```csharp
// ChickenPOS.API/Controllers/InvoicesController.cs
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InvoicesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        var query = db.Invoices.Include(i => i.Items).AsQueryable();
        if (from.HasValue) query = query.Where(i => i.CreatedAt >= from.Value);
        if (to.HasValue)   query = query.Where(i => i.CreatedAt < to.Value.AddDays(1));
        return Ok(await query.OrderByDescending(i => i.CreatedAt).ToListAsync());
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var invoice = await db.Invoices.Include(i => i.Items)
                                       .FirstOrDefaultAsync(i => i.Id == id);
        return invoice is null ? NotFound() : Ok(invoice);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInvoiceRequest request)
    {
        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var items = request.Items.Select(i =>
        {
            var product = products[i.ProductId];
            var subtotal = Math.Round(i.Weight * product.PricePerKg, 0);
            return new InvoiceItem
            {
                ProductId    = product.Id,
                ProductName  = product.Name,
                PricePerKg   = product.PricePerKg,
                Weight       = i.Weight,
                Subtotal     = subtotal
            };
        }).ToList();

        var invoice = new Invoice
        {
            TotalAmount = items.Sum(i => i.Subtotal),
            Items       = items
        };

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = invoice.Id }, invoice);
    }
}

public record InvoiceItemRequest(int ProductId, decimal Weight);
public record CreateInvoiceRequest(List<InvoiceItemRequest> Items, string? Note = null);
```

- [ ] **Step 4: Run tests — expect all pass**

```bash
dotnet test ChickenPOS.API.Tests --filter "InvoicesControllerTests"
```

Expected: `Passed! - 2 test(s)`

- [ ] **Step 5: Commit**

```bash
git add ChickenPOS.API/Controllers/InvoicesController.cs ChickenPOS.API.Tests/Invoices/
git commit -m "feat: add Invoices API with integration tests"
```

---

### Task 6: ScaleHub and ScaleBackgroundService

**Files:**
- Create: `ChickenPOS.API/Hubs/ScaleHub.cs`
- Create: `ChickenPOS.API/Services/ScaleBackgroundService.cs`
- Create: `ChickenPOS.API/Controllers/ConfigController.cs`
- Modify: `ChickenPOS.API/Program.cs`

- [ ] **Step 1: Create ScaleHub**

```csharp
// ChickenPOS.API/Hubs/ScaleHub.cs
using Microsoft.AspNetCore.SignalR;

namespace ChickenPOS.API.Hubs;

public class ScaleHub : Hub
{
    // Clients subscribe; server calls SendAsync("ReceiveWeight", value) via IHubContext
}
```

- [ ] **Step 2: Create ScaleBackgroundService**

```csharp
// ChickenPOS.API/Services/ScaleBackgroundService.cs
using System.IO.Ports;
using ChickenPOS.API.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ChickenPOS.API.Services;

public class ScaleBackgroundService(
    IHubContext<ScaleHub> hub,
    IConfiguration config,
    ILogger<ScaleBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReadScaleAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Scale disconnected. Retrying in 3 seconds...");
                await Task.Delay(3000, stoppingToken);
            }
        }
    }

    private async Task ReadScaleAsync(CancellationToken stoppingToken)
    {
        var portName = config["Scale:PortName"] ?? "COM3";
        var baudRate = int.Parse(config["Scale:BaudRate"] ?? "9600");

        using var port = new SerialPort(portName, baudRate)
        {
            ReadTimeout  = 2000,
            WriteTimeout = 500,
            NewLine      = "\r\n"
        };

        port.Open();
        logger.LogInformation("Scale connected on {Port} at {Baud} baud", portName, baudRate);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var line = await Task.Run(() => port.ReadLine(), stoppingToken);
                if (decimal.TryParse(line.Trim(),
                        System.Globalization.NumberStyles.AllowDecimalPoint,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var weight))
                {
                    await hub.Clients.All.SendAsync("ReceiveWeight", weight, stoppingToken);
                }
            }
            catch (TimeoutException)
            {
                // No data yet — keep waiting
            }
        }
    }
}
```

- [ ] **Step 3: Create ConfigController**

```csharp
// ChickenPOS.API/Controllers/ConfigController.cs
using Microsoft.AspNetCore.Mvc;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ConfigController(IConfiguration config) : ControllerBase
{
    [HttpGet("scale")]
    public IActionResult GetScale() => Ok(new
    {
        PortName = config["Scale:PortName"],
        BaudRate = config["Scale:BaudRate"]
    });

    // Note: updating appsettings at runtime requires IConfigurationRoot —
    // for simplicity config is read from appsettings.json and changed manually or
    // via environment variables. Extend if live config update is needed.
}
```

- [ ] **Step 4: Register ScaleHub and ScaleBackgroundService in Program.cs**

Add to `Program.cs` after existing registrations:

```csharp
// Add after builder.Services.AddSignalR();
builder.Services.AddHostedService<ChickenPOS.API.Services.ScaleBackgroundService>();

// Add after app.MapControllers();
app.MapHub<ChickenPOS.API.Hubs.ScaleHub>("/hubs/scale");
```

Also add the required using at the top of Program.cs:
```csharp
using ChickenPOS.API.Hubs;
using ChickenPOS.API.Services;
```

- [ ] **Step 5: Build to confirm no errors**

```bash
cd ~/source/chicken-pos
dotnet build ChickenPOS.API
```

Expected: `Build succeeded.`

- [ ] **Step 6: Commit**

```bash
git add ChickenPOS.API/
git commit -m "feat: add ScaleHub, ScaleBackgroundService, and ConfigController"
```

---

## Chunk 3: Print Service

### File Map

| File | Responsibility |
|------|---------------|
| `ChickenPOS.API/Services/PrintService.cs` | ESC/POS byte builder + raw Windows print |
| `ChickenPOS.API/Services/RawPrinterHelper.cs` | P/Invoke for sending raw bytes to printer |
| `ChickenPOS.API/Controllers/PrintController.cs` | POST endpoint to trigger print |
| `ChickenPOS.API.Tests/Print/PrintServiceTests.cs` | Unit tests for ESC/POS byte builder |

---

### Task 7: RawPrinterHelper (P/Invoke)

**Files:**
- Create: `ChickenPOS.API/Services/RawPrinterHelper.cs`

- [ ] **Step 1: Create RawPrinterHelper**

```csharp
// ChickenPOS.API/Services/RawPrinterHelper.cs
using System.Runtime.InteropServices;

namespace ChickenPOS.API.Services;

public static class RawPrinterHelper
{
    [DllImport("winspool.drv", CharSet = CharSet.Unicode, ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);

    [DllImport("winspool.drv", ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool ClosePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool StartDocPrinter(IntPtr hPrinter, int level, ref DOCINFOA di);

    [DllImport("winspool.drv", ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool EndDocPrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool StartPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool EndPagePrinter(IntPtr hPrinter);

    [DllImport("winspool.drv", ExactSpelling = false, CallingConvention = CallingConvention.StdCall)]
    private static extern bool WritePrinter(IntPtr hPrinter, IntPtr pBytes, int dwCount, out int dwWritten);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DOCINFOA
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string pDocName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pOutputFile;
        [MarshalAs(UnmanagedType.LPWStr)] public string pDataType;
    }

    public static bool SendBytesToPrinter(string printerName, byte[] bytes)
    {
        if (!OpenPrinter(printerName, out var hPrinter, IntPtr.Zero))
            throw new InvalidOperationException($"Cannot open printer: {printerName}");

        var di = new DOCINFOA { pDocName = "POS Receipt", pDataType = "RAW" };

        try
        {
            if (!StartDocPrinter(hPrinter, 1, ref di)) return false;
            if (!StartPagePrinter(hPrinter)) return false;

            var pBytes = Marshal.AllocCoTaskMem(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, pBytes, bytes.Length);
                WritePrinter(hPrinter, pBytes, bytes.Length, out _);
            }
            finally
            {
                Marshal.FreeCoTaskMem(pBytes);
            }

            EndPagePrinter(hPrinter);
            EndDocPrinter(hPrinter);
            return true;
        }
        finally
        {
            ClosePrinter(hPrinter);
        }
    }
}
```

- [ ] **Step 2: Build**

```bash
dotnet build ChickenPOS.API
```

Expected: `Build succeeded.`

- [ ] **Step 3: Commit**

```bash
git add ChickenPOS.API/Services/RawPrinterHelper.cs
git commit -m "feat: add RawPrinterHelper with P/Invoke for ESC/POS raw printing"
```

---

### Task 8: PrintService — ESC/POS Builder (TDD)

**Files:**
- Create: `ChickenPOS.API/Services/PrintService.cs`
- Create: `ChickenPOS.API.Tests/Print/PrintServiceTests.cs`

- [ ] **Step 1: Write failing unit tests for ESC/POS builder**

```csharp
// ChickenPOS.API.Tests/Print/PrintServiceTests.cs
using ChickenPOS.API.Models;
using ChickenPOS.API.Services;

namespace ChickenPOS.API.Tests.Print;

public class EscPosBuilderTests
{
    [Fact]
    public void BuildReceipt_ContainsShopName()
    {
        var invoice = MakeInvoice();
        var bytes = EscPosBuilder.Build(invoice, "CỬA HÀNG GÀ TƯƠI", "0901 234 567");
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("CỬA HÀNG GÀ TƯƠI", text);
    }

    [Fact]
    public void BuildReceipt_ContainsProductName()
    {
        var invoice = MakeInvoice();
        var bytes = EscPosBuilder.Build(invoice, "Shop", "123");
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("Đùi gà", text);
    }

    [Fact]
    public void BuildReceipt_ContainsTotalAmount()
    {
        var invoice = MakeInvoice();
        var bytes = EscPosBuilder.Build(invoice, "Shop", "123");
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("106250", text);
    }

    [Fact]
    public void BuildReceipt_StartsWithEscInitialize()
    {
        var invoice = MakeInvoice();
        var bytes = EscPosBuilder.Build(invoice, "Shop", "123");
        // ESC @ = 0x1B 0x40
        Assert.Equal(0x1B, bytes[0]);
        Assert.Equal(0x40, bytes[1]);
    }

    private static Invoice MakeInvoice() => new()
    {
        Id = 42,
        CreatedAt = new DateTime(2026, 3, 10, 14, 35, 0),
        TotalAmount = 106250m,
        Items =
        [
            new InvoiceItem
            {
                ProductName = "Đùi gà",
                PricePerKg  = 85000m,
                Weight      = 1.250m,
                Subtotal    = 106250m
            }
        ]
    };
}
```

- [ ] **Step 2: Run tests — expect failure**

```bash
dotnet test ChickenPOS.API.Tests --filter "EscPosBuilderTests"
```

Expected: FAIL — `EscPosBuilder not found`

- [ ] **Step 3: Create EscPosBuilder and PrintService**

```csharp
// ChickenPOS.API/Services/PrintService.cs
using System.Text;
using ChickenPOS.API.Data;
using ChickenPOS.API.Models;
using Microsoft.EntityFrameworkCore;

namespace ChickenPOS.API.Services;

public static class EscPosBuilder
{
    private static readonly byte[] Init       = [0x1B, 0x40];           // ESC @
    private static readonly byte[] Center     = [0x1B, 0x61, 0x01];    // ESC a 1
    private static readonly byte[] Left       = [0x1B, 0x61, 0x00];    // ESC a 0
    private static readonly byte[] BoldOn     = [0x1B, 0x45, 0x01];    // ESC E 1
    private static readonly byte[] BoldOff    = [0x1B, 0x45, 0x00];    // ESC E 0
    private static readonly byte[] LargeFontOn  = [0x1D, 0x21, 0x11];  // GS ! 17 (2x)
    private static readonly byte[] LargeFontOff = [0x1D, 0x21, 0x00];
    private static readonly byte[] Feed3      = [0x0A, 0x0A, 0x0A];
    private static readonly byte[] Cut        = [0x1D, 0x56, 0x42, 0x00]; // GS V B 0

    private static readonly Encoding Enc = Encoding.UTF8;

    public static byte[] Build(Invoice invoice, string shopName, string phone)
    {
        using var ms = new MemoryStream();

        void Write(byte[] b) => ms.Write(b);
        void Text(string s)  => ms.Write(Enc.GetBytes(s));
        void Line(string s = "") { Text(s); ms.WriteByte(0x0A); }
        void Separator()     => Line(new string('-', 32));

        Write(Init);

        // Header
        Write(Center); Write(BoldOn); Line(shopName); Write(BoldOff);
        Write(Center); Line($"DT: {phone}");
        Separator();

        // Invoice info
        Write(Left);
        Line($"HOA DON #{invoice.Id:D4}");
        Line(invoice.CreatedAt.ToString("dd/MM/yyyy  HH:mm"));
        Separator();

        // Items
        foreach (var item in invoice.Items)
        {
            Line(item.ProductName);
            var detail = $"  {item.Weight:0.000} kg x {item.PricePerKg:#,##0}";
            var sub    = $"{item.Subtotal:#,##0}";
            Line($"{detail,-24}{sub,8}");
        }

        Separator();

        // Total
        Write(Center); Write(LargeFontOn);
        Line($"TONG CONG: {invoice.TotalAmount:#,##0}d");
        Write(LargeFontOff);

        Separator();
        Write(Center); Line("Cam on quy khach!");
        Write(Center); Line("Hen gap lai!");

        Write(Feed3);
        Write(Cut);

        return ms.ToArray();
    }
}

public class PrintService(AppDbContext db, IConfiguration config)
{
    public async Task PrintInvoiceAsync(int invoiceId)
    {
        var invoice = await db.Invoices
            .Include(i => i.Items)
            .FirstOrDefaultAsync(i => i.Id == invoiceId)
            ?? throw new KeyNotFoundException($"Invoice {invoiceId} not found");

        var printerName = config["Printing:PrinterName"] ?? "POS-80";
        var shopName    = config["Shop:Name"] ?? "CUA HANG GA TUOI";
        var phone       = config["Shop:Phone"] ?? "";

        var bytes = EscPosBuilder.Build(invoice, shopName, phone);
        RawPrinterHelper.SendBytesToPrinter(printerName, bytes);
    }
}
```

- [ ] **Step 4: Run tests — expect all pass**

```bash
dotnet test ChickenPOS.API.Tests --filter "EscPosBuilderTests"
```

Expected: `Passed! - 4 test(s)`

- [ ] **Step 5: Commit**

```bash
git add ChickenPOS.API/Services/ ChickenPOS.API.Tests/Print/
git commit -m "feat: add EscPosBuilder and PrintService with unit tests"
```

---

### Task 9: PrintController

**Files:**
- Create: `ChickenPOS.API/Controllers/PrintController.cs`
- Modify: `ChickenPOS.API/Program.cs`

- [ ] **Step 1: Create PrintController**

```csharp
// ChickenPOS.API/Controllers/PrintController.cs
using ChickenPOS.API.Services;
using Microsoft.AspNetCore.Mvc;

namespace ChickenPOS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PrintController(PrintService printService) : ControllerBase
{
    [HttpPost("{invoiceId}")]
    public async Task<IActionResult> Print(int invoiceId)
    {
        try
        {
            await printService.PrintInvoiceAsync(invoiceId);
            return Ok(new { Message = "Đã in hóa đơn thành công" });
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { Message = $"Không tìm thấy hóa đơn #{invoiceId}" });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { Message = $"Lỗi in: {ex.Message}" });
        }
    }
}
```

- [ ] **Step 2: Register PrintService in Program.cs**

Add to `Program.cs`:
```csharp
builder.Services.AddScoped<PrintService>();
```

Also add to `appsettings.json` under root:
```json
"Shop": {
  "Name": "CỬA HÀNG GÀ TƯƠI",
  "Phone": "0901 234 567"
}
```

- [ ] **Step 3: Build**

```bash
dotnet build ChickenPOS.API
```

Expected: `Build succeeded.`

- [ ] **Step 4: Commit**

```bash
git add ChickenPOS.API/
git commit -m "feat: add PrintController and register PrintService"
```

---

## Chunk 4: Blazor WebAssembly Client

### File Map

| File | Responsibility |
|------|---------------|
| `ChickenPOS.Client/Services/ApiService.cs` | Typed HTTP calls to API |
| `ChickenPOS.Client/Services/ScaleHubService.cs` | SignalR connection, weight subscription |
| `ChickenPOS.Client/Pages/BanHang.razor` | Main billing screen |
| `ChickenPOS.Client/Pages/SanPham.razor` | Product management |
| `ChickenPOS.Client/Pages/LichSu.razor` | Invoice history |
| `ChickenPOS.Client/Pages/CaiDat.razor` | Settings (COM port info) |
| `ChickenPOS.Client/Layout/MainLayout.razor` | Navigation shell |
| `ChickenPOS.Client/wwwroot/index.html` | Base HTML, font, charset UTF-8 |
| `ChickenPOS.Client/Program.cs` | Register services, configure API base URL |

---

### Task 10: Blazor Client Setup and ApiService

**Files:**
- Modify: `ChickenPOS.Client/wwwroot/index.html`
- Modify: `ChickenPOS.Client/Program.cs`
- Create: `ChickenPOS.Client/Services/ApiService.cs`
- Create: `ChickenPOS.Client/Services/ScaleHubService.cs`
- Modify: `ChickenPOS.Client/Layout/MainLayout.razor`

- [ ] **Step 1: Update index.html for Vietnamese charset**

Replace `<head>` section in `ChickenPOS.Client/wwwroot/index.html`:

```html
<!DOCTYPE html>
<html lang="vi">
<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>POS Cửa Hàng Gà</title>
    <base href="/" />
    <link rel="stylesheet" href="app.css" />
    <link rel="stylesheet" href="ChickenPOS.Client.styles.css" />
</head>
<body>
    <div id="app">
        <svg class="loading-progress">
            <circle r="40%" cx="50%" cy="50%" />
            <circle r="40%" cx="50%" cy="50%" />
        </svg>
        <div class="loading-progress-text"></div>
    </div>
    <div id="blazor-error-ui">Đã xảy ra lỗi. <a href="" class="reload">Tải lại</a></div>
    <script src="_framework/blazor.webassembly.js"></script>
</body>
</html>
```

- [ ] **Step 2: Register HttpClient in Program.cs**

Replace `ChickenPOS.Client/Program.cs`:

```csharp
using ChickenPOS.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBase = builder.Configuration["ApiBaseUrl"] ?? "http://localhost:5000";

builder.Services.AddScoped(sp =>
    new HttpClient { BaseAddress = new Uri(apiBase) });
builder.Services.AddScoped<ApiService>();
builder.Services.AddScoped<ScaleHubService>();

await builder.Build().RunAsync();
```

- [ ] **Step 3: Add appsettings.json to wwwroot**

Create `ChickenPOS.Client/wwwroot/appsettings.json`:

```json
{
  "ApiBaseUrl": "http://localhost:5000"
}
```

- [ ] **Step 4: Create ApiService**

```csharp
// ChickenPOS.Client/Services/ApiService.cs
using System.Net.Http.Json;

namespace ChickenPOS.Client.Services;

public record ProductDto(int Id, string Name, decimal PricePerKg, bool IsActive);
public record InvoiceItemDto(int ProductId, decimal Weight);
public record CreateInvoiceDto(List<InvoiceItemDto> Items, string? Note = null);
public record InvoiceItemResultDto(string ProductName, decimal PricePerKg, decimal Weight, decimal Subtotal);
public record InvoiceResultDto(int Id, DateTime CreatedAt, decimal TotalAmount, List<InvoiceItemResultDto> Items);

public class ApiService(HttpClient http)
{
    // Products
    public Task<List<ProductDto>?> GetProductsAsync() =>
        http.GetFromJsonAsync<List<ProductDto>>("api/products");

    public Task<HttpResponseMessage> CreateProductAsync(string name, decimal pricePerKg) =>
        http.PostAsJsonAsync("api/products", new { Name = name, PricePerKg = pricePerKg });

    public Task<HttpResponseMessage> UpdateProductAsync(int id, string name, decimal pricePerKg) =>
        http.PutAsJsonAsync($"api/products/{id}", new { Name = name, PricePerKg = pricePerKg });

    public Task<HttpResponseMessage> DeleteProductAsync(int id) =>
        http.DeleteAsync($"api/products/{id}");

    // Invoices
    public Task<HttpResponseMessage> CreateInvoiceAsync(CreateInvoiceDto dto) =>
        http.PostAsJsonAsync("api/invoices", dto);

    public Task<List<InvoiceResultDto>?> GetInvoicesAsync(DateTime? from, DateTime? to)
    {
        var url = "api/invoices";
        var qs = new List<string>();
        if (from.HasValue) qs.Add($"from={from.Value:yyyy-MM-dd}");
        if (to.HasValue)   qs.Add($"to={to.Value:yyyy-MM-dd}");
        if (qs.Count > 0)  url += "?" + string.Join("&", qs);
        return http.GetFromJsonAsync<List<InvoiceResultDto>>(url);
    }

    // Print
    public Task<HttpResponseMessage> PrintInvoiceAsync(int invoiceId) =>
        http.PostAsync($"api/print/{invoiceId}", null);
}
```

- [ ] **Step 5: Create ScaleHubService**

```csharp
// ChickenPOS.Client/Services/ScaleHubService.cs
using Microsoft.AspNetCore.SignalR.Client;

namespace ChickenPOS.Client.Services;

public class ScaleHubService : IAsyncDisposable
{
    private HubConnection? _connection;
    public decimal CurrentWeight { get; private set; }
    public event Action? WeightChanged;

    public async Task StartAsync(string hubUrl)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(hubUrl)
            .WithAutomaticReconnect()
            .Build();

        _connection.On<decimal>("ReceiveWeight", weight =>
        {
            CurrentWeight = weight;
            WeightChanged?.Invoke();
        });

        await _connection.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
    }
}
```

- [ ] **Step 6: Update MainLayout navigation (Vietnamese)**

Replace `ChickenPOS.Client/Layout/MainLayout.razor`:

```razor
@inherits LayoutComponentBase

<div class="page">
    <div class="sidebar">
        <nav class="nav flex-column p-3">
            <h5 class="text-white mb-3">🐔 POS Cửa Hàng Gà</h5>
            <NavLink class="nav-link text-white" href="" Match="NavLinkMatch.All">
                💰 Bán hàng
            </NavLink>
            <NavLink class="nav-link text-white" href="san-pham">
                📦 Sản phẩm
            </NavLink>
            <NavLink class="nav-link text-white" href="lich-su">
                📋 Lịch sử
            </NavLink>
            <NavLink class="nav-link text-white" href="cai-dat">
                ⚙️ Cài đặt
            </NavLink>
        </nav>
    </div>

    <main class="main-content">
        <article>@Body</article>
    </main>
</div>
```

- [ ] **Step 7: Build client**

```bash
cd ~/source/chicken-pos
dotnet build ChickenPOS.Client
```

Expected: `Build succeeded.`

- [ ] **Step 8: Commit**

```bash
git add ChickenPOS.Client/
git commit -m "feat: setup Blazor client with ApiService and ScaleHubService"
```

---

### Task 11: BanHang (Billing Screen)

**Files:**
- Create: `ChickenPOS.Client/Pages/BanHang.razor`

- [ ] **Step 1: Create BanHang.razor**

```razor
@* ChickenPOS.Client/Pages/BanHang.razor *@
@page "/"
@using ChickenPOS.Client.Services
@inject ApiService Api
@inject ScaleHubService ScaleHub
@implements IAsyncDisposable

<h3>Bán Hàng</h3>

<div class="row g-3">
    <!-- Left: product selector + scale -->
    <div class="col-md-6">
        <div class="card p-3 mb-3">
            <h5>Chọn sản phẩm</h5>
            <div class="row g-2">
                @foreach (var p in _products)
                {
                    <div class="col-6">
                        <button class="btn btn-outline-primary w-100 py-3"
                                style="@(_selected?.Id == p.Id ? "background:#0d6efd;color:white" : "")"
                                @onclick="() => _selected = p">
                            @p.Name<br />
                            <small>@p.PricePerKg.ToString("#,##0")đ/kg</small>
                        </button>
                    </div>
                }
            </div>
        </div>

        <div class="card p-3 mb-3 text-center" style="background:#fff3cd">
            <div class="text-muted small">⚖️ CÂN HIỆN TẠI</div>
            <div class="display-4 fw-bold text-danger">@ScaleHub.CurrentWeight.ToString("0.000") kg</div>
            <div class="text-muted small">Đặt hàng lên cân → nhấn "Thêm vào đơn"</div>
        </div>

        <button class="btn btn-success w-100 py-2" @onclick="AddItem"
                disabled="@(_selected is null || ScaleHub.CurrentWeight <= 0)">
            ✅ Thêm vào đơn hàng
        </button>

        @if (!string.IsNullOrEmpty(_error))
        {
            <div class="alert alert-danger mt-2">@_error</div>
        }
    </div>

    <!-- Right: current order -->
    <div class="col-md-6">
        <div class="card p-3">
            <h5>Đơn hàng hiện tại</h5>
            @if (_orderItems.Count == 0)
            {
                <p class="text-muted">Chưa có mặt hàng nào</p>
            }
            else
            {
                <table class="table table-sm">
                    <thead>
                        <tr>
                            <th>Sản phẩm</th>
                            <th>KG</th>
                            <th>Đơn giá</th>
                            <th class="text-end">Thành tiền</th>
                            <th></th>
                        </tr>
                    </thead>
                    <tbody>
                        @foreach (var item in _orderItems)
                        {
                            <tr>
                                <td>@item.Name</td>
                                <td>@item.Weight.ToString("0.000")</td>
                                <td>@item.PricePerKg.ToString("#,##0")</td>
                                <td class="text-end">@item.Subtotal.ToString("#,##0")</td>
                                <td>
                                    <button class="btn btn-sm btn-outline-danger"
                                            @onclick="() => _orderItems.Remove(item)">✕</button>
                                </td>
                            </tr>
                        }
                    </tbody>
                </table>

                <div class="text-end fw-bold fs-4 text-danger mb-3">
                    TỔNG: @Total.ToString("#,##0")đ
                </div>

                <div class="d-flex gap-2">
                    <button class="btn btn-outline-danger flex-fill" @onclick="ClearOrder">
                        🗑️ Hủy đơn
                    </button>
                    <button class="btn btn-primary flex-fill" @onclick="PrintInvoice"
                            disabled="@_printing">
                        @(_printing ? "Đang in..." : "🖨️ In hóa đơn")
                    </button>
                </div>
            }
        </div>
    </div>
</div>

@code {
    private List<ProductDto> _products = [];
    private ProductDto? _selected;
    private List<OrderItem> _orderItems = [];
    private string _error = string.Empty;
    private bool _printing;

    private decimal Total => _orderItems.Sum(i => i.Subtotal);

    protected override async Task OnInitializedAsync()
    {
        _products = await Api.GetProductsAsync() ?? [];
        ScaleHub.WeightChanged += () => InvokeAsync(StateHasChanged);

        var hubUrl = "http://localhost:5000/hubs/scale";
        await ScaleHub.StartAsync(hubUrl);
    }

    private void AddItem()
    {
        if (_selected is null || ScaleHub.CurrentWeight <= 0) return;
        var subtotal = Math.Round(_selected.PricePerKg * ScaleHub.CurrentWeight, 0);
        _orderItems.Add(new OrderItem(
            _selected.Id, _selected.Name, _selected.PricePerKg,
            ScaleHub.CurrentWeight, subtotal));
        _selected = null;
    }

    private void ClearOrder() => _orderItems.Clear();

    private async Task PrintInvoice()
    {
        if (_orderItems.Count == 0) return;
        _printing = true;
        _error = string.Empty;

        try
        {
            var dto = new CreateInvoiceDto(
                _orderItems.Select(i => new InvoiceItemDto(i.ProductId, i.Weight)).ToList());
            var response = await Api.CreateInvoiceAsync(dto);
            if (!response.IsSuccessStatusCode)
            {
                _error = "Lỗi khi lưu hóa đơn.";
                return;
            }

            var invoice = await response.Content.ReadFromJsonAsync<InvoiceResultDto>();
            if (invoice is not null)
            {
                await Api.PrintInvoiceAsync(invoice.Id);
                _orderItems.Clear();
            }
        }
        catch (Exception ex)
        {
            _error = $"Lỗi: {ex.Message}";
        }
        finally
        {
            _printing = false;
        }
    }

    public async ValueTask DisposeAsync() => await ScaleHub.DisposeAsync();

    private record OrderItem(int ProductId, string Name, decimal PricePerKg, decimal Weight, decimal Subtotal);
}
```

- [ ] **Step 2: Build**

```bash
dotnet build ChickenPOS.Client
```

Expected: `Build succeeded.`

- [ ] **Step 3: Commit**

```bash
git add ChickenPOS.Client/Pages/BanHang.razor
git commit -m "feat: add BanHang billing screen with live scale and order management"
```

---

### Task 12: SanPham (Product Management)

**Files:**
- Create: `ChickenPOS.Client/Pages/SanPham.razor`

- [ ] **Step 1: Create SanPham.razor**

```razor
@* ChickenPOS.Client/Pages/SanPham.razor *@
@page "/san-pham"
@using ChickenPOS.Client.Services
@inject ApiService Api

<h3>Quản Lý Sản Phẩm</h3>

<!-- Add/Edit form -->
<div class="card p-3 mb-4" style="max-width:400px">
    <h5>@(_editId.HasValue ? "Sửa sản phẩm" : "Thêm sản phẩm mới")</h5>
    <div class="mb-2">
        <label class="form-label">Tên sản phẩm</label>
        <input class="form-control" @bind="_name" placeholder="VD: Đùi gà" />
    </div>
    <div class="mb-2">
        <label class="form-label">Giá / kg (đồng)</label>
        <input class="form-control" type="number" @bind="_price" placeholder="VD: 85000" />
    </div>
    @if (!string.IsNullOrEmpty(_formError))
    {
        <div class="alert alert-danger py-1">@_formError</div>
    }
    <div class="d-flex gap-2">
        <button class="btn btn-primary" @onclick="SaveProduct">
            @(_editId.HasValue ? "Lưu thay đổi" : "Thêm mới")
        </button>
        @if (_editId.HasValue)
        {
            <button class="btn btn-outline-secondary" @onclick="CancelEdit">Hủy</button>
        }
    </div>
</div>

<!-- Product list -->
<table class="table table-hover" style="max-width:600px">
    <thead>
        <tr>
            <th>#</th>
            <th>Tên sản phẩm</th>
            <th class="text-end">Giá / kg</th>
            <th></th>
        </tr>
    </thead>
    <tbody>
        @foreach (var p in _products)
        {
            <tr>
                <td>@p.Id</td>
                <td>@p.Name</td>
                <td class="text-end">@p.PricePerKg.ToString("#,##0")đ</td>
                <td>
                    <button class="btn btn-sm btn-outline-secondary me-1"
                            @onclick="() => StartEdit(p)">Sửa</button>
                    <button class="btn btn-sm btn-outline-danger"
                            @onclick="() => DeleteProduct(p.Id)">Xóa</button>
                </td>
            </tr>
        }
    </tbody>
</table>

@code {
    private List<ProductDto> _products = [];
    private string _name = string.Empty;
    private decimal _price;
    private int? _editId;
    private string _formError = string.Empty;

    protected override async Task OnInitializedAsync() =>
        _products = await Api.GetProductsAsync() ?? [];

    private void StartEdit(ProductDto p)
    {
        _editId = p.Id; _name = p.Name; _price = p.PricePerKg;
    }

    private void CancelEdit()
    {
        _editId = null; _name = string.Empty; _price = 0; _formError = string.Empty;
    }

    private async Task SaveProduct()
    {
        _formError = string.Empty;
        if (string.IsNullOrWhiteSpace(_name)) { _formError = "Vui lòng nhập tên sản phẩm."; return; }
        if (_price <= 0) { _formError = "Giá phải lớn hơn 0."; return; }

        if (_editId.HasValue)
            await Api.UpdateProductAsync(_editId.Value, _name, _price);
        else
            await Api.CreateProductAsync(_name, _price);

        _products = await Api.GetProductsAsync() ?? [];
        CancelEdit();
    }

    private async Task DeleteProduct(int id)
    {
        await Api.DeleteProductAsync(id);
        _products = await Api.GetProductsAsync() ?? [];
    }
}
```

- [ ] **Step 2: Build**

```bash
dotnet build ChickenPOS.Client
```

- [ ] **Step 3: Commit**

```bash
git add ChickenPOS.Client/Pages/SanPham.razor
git commit -m "feat: add SanPham product management page"
```

---

### Task 13: LichSu (Invoice History) and CaiDat (Settings)

**Files:**
- Create: `ChickenPOS.Client/Pages/LichSu.razor`
- Create: `ChickenPOS.Client/Pages/CaiDat.razor`

- [ ] **Step 1: Create LichSu.razor**

```razor
@* ChickenPOS.Client/Pages/LichSu.razor *@
@page "/lich-su"
@using ChickenPOS.Client.Services
@inject ApiService Api

<h3>Lịch Sử Hóa Đơn</h3>

<div class="d-flex gap-3 mb-3 align-items-end">
    <div>
        <label class="form-label">Từ ngày</label>
        <input class="form-control" type="date" @bind="_from" />
    </div>
    <div>
        <label class="form-label">Đến ngày</label>
        <input class="form-control" type="date" @bind="_to" />
    </div>
    <button class="btn btn-primary" @onclick="LoadInvoices">Tìm kiếm</button>
</div>

@if (_invoices.Count == 0)
{
    <p class="text-muted">Không có hóa đơn nào trong khoảng thời gian này.</p>
}
else
{
    <table class="table table-hover">
        <thead>
            <tr>
                <th>#</th>
                <th>Ngày giờ</th>
                <th>Số mặt hàng</th>
                <th class="text-end">Tổng cộng</th>
                <th></th>
            </tr>
        </thead>
        <tbody>
            @foreach (var inv in _invoices)
            {
                <tr>
                    <td>@inv.Id</td>
                    <td>@inv.CreatedAt.ToString("dd/MM/yyyy HH:mm")</td>
                    <td>@inv.Items.Count</td>
                    <td class="text-end fw-bold">@inv.TotalAmount.ToString("#,##0")đ</td>
                    <td>
                        <button class="btn btn-sm btn-outline-secondary"
                                @onclick="() => _expanded = _expanded == inv.Id ? null : inv.Id">
                            Chi tiết
                        </button>
                    </td>
                </tr>
                @if (_expanded == inv.Id)
                {
                    <tr>
                        <td colspan="5" class="ps-4 bg-light">
                            <table class="table table-sm mb-0">
                                <thead>
                                    <tr>
                                        <th>Sản phẩm</th><th>KG</th><th>Đơn giá</th><th class="text-end">Thành tiền</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    @foreach (var item in inv.Items)
                                    {
                                        <tr>
                                            <td>@item.ProductName</td>
                                            <td>@item.Weight.ToString("0.000")</td>
                                            <td>@item.PricePerKg.ToString("#,##0")</td>
                                            <td class="text-end">@item.Subtotal.ToString("#,##0")</td>
                                        </tr>
                                    }
                                </tbody>
                            </table>
                        </td>
                    </tr>
                }
            }
        </tbody>
    </table>
}

@code {
    private List<InvoiceResultDto> _invoices = [];
    private DateTime _from = DateTime.Today;
    private DateTime _to   = DateTime.Today;
    private int? _expanded;

    protected override async Task OnInitializedAsync() => await LoadInvoices();

    private async Task LoadInvoices() =>
        _invoices = await Api.GetInvoicesAsync(_from, _to) ?? [];
}
```

- [ ] **Step 2: Create CaiDat.razor**

```razor
@* ChickenPOS.Client/Pages/CaiDat.razor *@
@page "/cai-dat"
@using System.Net.Http.Json
@inject HttpClient Http

<h3>Cài Đặt</h3>

<div class="card p-4" style="max-width:400px">
    <h5>Thông tin cấu hình cân</h5>
    @if (_config is null)
    {
        <p>Đang tải...</p>
    }
    else
    {
        <div class="mb-2">
            <label class="form-label fw-bold">Cổng COM:</label>
            <span class="ms-2">@_config.PortName</span>
        </div>
        <div class="mb-2">
            <label class="form-label fw-bold">Tốc độ baud:</label>
            <span class="ms-2">@_config.BaudRate</span>
        </div>
        <hr />
        <p class="text-muted small">
            Để thay đổi cổng COM hoặc tên máy in, chỉnh sửa file
            <code>appsettings.json</code> của ChickenPOS.API và khởi động lại.
        </p>
    }
</div>

@code {
    private ScaleConfig? _config;

    protected override async Task OnInitializedAsync() =>
        _config = await Http.GetFromJsonAsync<ScaleConfig>("api/config/scale");

    private record ScaleConfig(string PortName, int BaudRate);
}
```

- [ ] **Step 3: Build entire solution**

```bash
cd ~/source/chicken-pos
dotnet build
```

Expected: `Build succeeded. 0 Error(s)`

- [ ] **Step 4: Run all tests**

```bash
dotnet test
```

Expected: All tests pass.

- [ ] **Step 5: Commit**

```bash
git add ChickenPOS.Client/Pages/
git commit -m "feat: add LichSu invoice history and CaiDat settings pages"
```

---

### Task 14: Final Integration Smoke Test

- [ ] **Step 1: Start the API**

```bash
cd ~/source/chicken-pos/ChickenPOS.API
dotnet run
```

Expected: API listening on `http://localhost:5000`. ScaleBackgroundService will log a warning about COM3 not being available (expected on dev machine).

- [ ] **Step 2: Start the Blazor client**

Open a new terminal:

```bash
cd ~/source/chicken-pos/ChickenPOS.Client
dotnet run
```

Expected: Blazor client running on `http://localhost:5001`.

- [ ] **Step 3: Verify all pages load**

Open browser to `http://localhost:5001` and check:
- [ ] Bán hàng (`/`) loads with empty product grid and scale showing `0.000 kg`
- [ ] Sản phẩm (`/san-pham`) loads with add form
- [ ] Lịch sử (`/lich-su`) loads with date filter
- [ ] Cài đặt (`/cai-dat`) loads and shows COM3 / 9600

- [ ] **Step 4: End-to-end product + invoice flow**

1. Go to `/san-pham` → add "Đùi gà" at 85,000đ/kg → verify it appears in list
2. Go to `/` → select "Đùi gà" → (manually call `POST /api/invoices` via curl or API test to simulate weight)
3. Go to `/lich-su` → verify invoice appears

- [ ] **Step 5: Final commit**

```bash
cd ~/source/chicken-pos
git add .
git commit -m "chore: complete POS system implementation"
```

---

## Summary

| Chunk | Tasks | Key Outputs |
|-------|-------|-------------|
| 1 — Foundation | 1-4 | Solution, DB, Products API + tests |
| 2 — Invoices & Scale | 5-6 | Invoices API + SignalR scale service |
| 3 — Print | 7-9 | ESC/POS builder, raw print, PrintController |
| 4 — Blazor Client | 10-14 | All UI pages in Vietnamese, full integration |

**Run all tests at any time with:**
```bash
cd ~/source/chicken-pos
dotnet test
```
