# Inventory Management Feature Design

**Date:** 2026-03-11
**Project:** ChickenPOS
**Status:** Approved

---

## Overview

Add an Inventory Management feature to the existing Chicken POS system. The feature tracks stock levels per product, records stock-in events, auto-deducts inventory on sale, maintains a full transaction history, and provides a daily sales summary.

**Tech stack:** .NET 9 Web API · Blazor WebAssembly · SQL Server · Entity Framework Core

---

## Constraints & Decisions

- All quantities are in **kg** (decimal, 3 decimal places — max 9,999.999 kg per product, matching existing `InvoiceItem.Weight`).
- Sales that exceed available stock are **allowed** (stock may go negative).
- Stock-in records only **quantity and date** — no supplier tracking.
- Architecture: **Option B — Separate Inventory table + Transaction Log** (materialized balance with full audit trail).
- All timestamps stored in **UTC**. "Today" is defined as `DateTime.UtcNow.Date` (UTC midnight to midnight).

---

## Database Schema

### `Inventory` table
One row per product. Holds the materialized (pre-computed) current stock.

| Column | Type | Notes |
|---|---|---|
| `Id` | int, PK | |
| `ProductId` | int, FK → Products | Unique — one row per product |
| `CurrentStockKg` | decimal(10,3) | Can go negative; default 0 |
| `UpdatedAt` | datetime (UTC) | Last modified timestamp |

### `InventoryTransaction` table
Full audit log of every inventory change.

| Column | Type | Notes |
|---|---|---|
| `Id` | int, PK | |
| `ProductId` | int, FK → Products | |
| `Type` | enum | `StockIn = 1`, `Sale = 2`, `Adjustment = 3` |
| `QuantityKg` | decimal(10,3) | Positive = added, Negative = deducted |
| `Note` | string(200), nullable | Optional description |
| `ReferenceId` | int?, nullable | Links to `InvoiceId` for Sale transactions |
| `CreatedAt` | datetime (UTC) | |

**Key design decisions:**
- Sign convention (+/-) on `QuantityKg` keeps the ledger simple — no separate debit/credit columns.
- `ReferenceId` enables tracing any Sale transaction back to its invoice.
- An `Inventory` row is created (with `CurrentStockKg = quantityKg`) on first stock-in if one does not yet exist for the product.
- `Adjustment = 3` exists in the enum for future extensibility (stock correction, loss, etc.) but has no UI in this release. The API does not expose an adjustment endpoint yet.

---

## EF Core Configuration

### Navigation properties

**`Inventory` model:**
- `ProductId` FK (int) — navigation `Product? Product`

**`InventoryTransaction` model:**
- `ProductId` FK (int) — navigation `Product? Product`
- `ReferenceId` is a plain nullable int (no EF navigation to Invoice — decoupled by design)

### `OnModelCreating` configuration

```
Inventory:
  - ProductId: unique index, no cascade delete (protect against accidental product deletion)
  - CurrentStockKg: precision(10, 3), default 0
  - UpdatedAt: required

InventoryTransaction:
  - ProductId: FK, no cascade delete
  - QuantityKg: precision(10, 3)
  - Note: max length 200, nullable
  - Type: stored as int
  - CreatedAt: required
```

### Migration

After implementing models and `AppDbContext` changes:

```bash
dotnet ef migrations add AddInventoryManagement --project ChickenPOS.API
dotnet ef database update --project ChickenPOS.API
```

No custom SQL required; standard EF Core schema creation. Review the generated migration file in `ChickenPOS.API/Migrations/` before applying.

---

## Request / Response DTOs

### `POST /inventory/stock-in`

**Request: `StockInRequest`**
```
int    ProductId     // must reference an existing, active Product
decimal QuantityKg   // must be > 0, max 3 decimal places
string? Note         // optional, max 200 chars
```

**Response: `StockInResponse`**
```
int     ProductId
string  ProductName
decimal NewStockKg       // CurrentStockKg after operation
decimal QuantityAdded
DateTime TransactionAt   // UTC
```

### `GET /inventory`

**Response: `InventoryDto[]`**
```
int     ProductId
string  ProductName
decimal CurrentStockKg
DateTime UpdatedAt       // UTC
```

### `GET /inventory/transactions`

**Query params:** `page` (default 1), `pageSize` (default 50), `productId?` (optional filter)

**Response:**
```
{
  items: InventoryTransactionDto[],
  total: int,
  page: int,
  pageSize: int,
  totalPages: int
}
```

**`InventoryTransactionDto`:**
```
int     Id
int     ProductId
string  ProductName
string  Type              // "Nhập kho" | "Bán hàng" | "Điều chỉnh"
decimal QuantityKg
string? Note
int?    ReferenceId
DateTime CreatedAt        // UTC
```

### `GET /inventory/today-summary`

**Response: `TodaySummaryItemDto[]`**
```
int     ProductId
string  ProductName
decimal TotalKgSold       // sum of |QuantityKg| for Sale transactions today (UTC)
```

---

## Backend Architecture

### New files

```
ChickenPOS.API/
  Models/
    Inventory.cs
    InventoryTransaction.cs
    InventoryTransactionType.cs     ← enum: StockIn=1, Sale=2, Adjustment=3
  Services/
    IInventoryService.cs
    InventoryService.cs
  Controllers/
    InventoryController.cs
```

### `InventoryService` methods

| Method | Description |
|---|---|
| `StockInAsync(StockInRequest)` | Upserts `Inventory.CurrentStockKg` and logs a `StockIn` transaction atomically. Returns `StockInResponse`. |
| `DeductSaleAsync(int invoiceId, IEnumerable<InvoiceItem> items)` | Deducts each item's weight from `Inventory` and logs a `Sale` transaction per item. Called from invoice creation. |
| `GetAllStockAsync()` | Returns `InventoryDto[]` for all products. |
| `GetTransactionHistoryAsync(int page, int pageSize, int? productId)` | Returns paginated transaction log, newest first. |
| `GetTodaySummaryAsync()` | Sums `Sale` transactions for today (UTC), grouped by product. |

### API endpoints

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/inventory` | Current stock for all products |
| `POST` | `/inventory/stock-in` | Record a stock-in event |
| `GET` | `/inventory/transactions` | Full paginated transaction history |
| `GET` | `/inventory/today-summary` | Today's sales totals |

### Input validation

- `QuantityKg` must be > 0 for StockIn; Return `400 BadRequest` if ≤ 0.
- `ProductId` must reference an existing, active `Product`; Return `400 BadRequest` if not found.
- `Note` max 200 characters.

### Error handling

**`StockInAsync`:**
- `ProductId` not found → throw `ArgumentException` → controller returns `400 BadRequest: "Sản phẩm không tồn tại."`
- `QuantityKg ≤ 0` → controller validates and returns `400 BadRequest: "Số lượng phải lớn hơn 0."`
- DB failure → exception propagates → controller returns `500 Internal Server Error`

**`DeductSaleAsync`:**
- Product not found in `Inventory` table → auto-create row with `CurrentStockKg = -quantityKg` (stock allowed to go negative per requirement).
- Any item failure → all changes roll back (EF Core tracks all within the same `DbContext` transaction).
- If `DeductSaleAsync` throws → invoice creation also rolls back (no invoice created).

**`GetTransactionHistoryAsync` (query validation):**
- `productId` filter references non-existent product → return empty result set (silent, no 404).
- `page ≤ 0` → clamp to 1.
- `pageSize ≤ 0` → clamp to 50; `pageSize > 200` → clamp to 200.
- DB failure → exception propagates → controller returns `500 Internal Server Error`.

**`GetTodaySummaryAsync`:**
- No sales today → return empty array (not an error).
- DB failure → exception propagates → controller returns `500 Internal Server Error`.

---

## Integration with Existing Code

### `InvoicesController.CreateInvoice`

The existing invoice creation is extended to deduct inventory atomically:

```
1. Validate invoice and items (existing)
2. Create Invoice and InvoiceItems entities (existing)
3. Call await inventoryService.DeductSaleAsync(invoice.Id, invoice.Items)
   ↑ mutates Inventory rows + appends InventoryTransaction rows in-memory
4. Call await db.SaveChangesAsync()
   ↑ commits Invoice + InvoiceItems + Inventory + InventoryTransaction in one DB transaction
5. Return 201 CreatedAtAction (existing)
```

`IInventoryService` is injected via constructor DI into `InvoicesController`. The service does **not** call `SaveChangesAsync` itself — it only stages changes on the shared `DbContext`.

---

## Frontend Architecture

### New pages

```
ChickenPOS.Client/
  Pages/
    TonKho.razor            ← /ton-kho
    NhapKho.razor           ← /nhap-kho
    LichSuTonKho.razor      ← /lich-su-ton-kho
    BanHangHomNay.razor     ← /ban-hang-hom-nay
```

### Page descriptions

| Page | Route | Description |
|---|---|---|
| **TonKho** | `/ton-kho` | Table: Product, Current Stock (kg). Negative values highlighted in red. |
| **NhapKho** | `/nhap-kho` | Form: active product dropdown + kg input + optional note. Submits to `POST /inventory/stock-in`. Success/error feedback shown inline. |
| **LichSuTonKho** | `/lich-su-ton-kho` | Paginated table (50/page): Date, Product, Type, ±Quantity (kg), Note. Newest first. Optional filter by product. |
| **BanHangHomNay** | `/ban-hang-hom-nay` | Today's date header. Table: Product + Total kg sold today. Auto-loads on open. |

### Supporting changes

- **`NavMenu.razor`** — 4 new nav links: Tồn Kho, Nhập Kho, Lịch Sử Tồn Kho, Bán Hàng Hôm Nay.
- **`ApiService.cs`** — 4 new async methods matching the new endpoints.

---

## Data Flow

```
Stock-In:
  User fills NhapKho form
  → POST /inventory/stock-in
  → Validate ProductId and QuantityKg
  → InventoryService.StockInAsync
  → Upsert Inventory.CurrentStockKg + INSERT InventoryTransaction (type=StockIn)
  → SaveChangesAsync — committed as one DB transaction
  → Return StockInResponse

Sale (existing flow, extended):
  User prints invoice on BanHang page
  → POST /invoices (existing endpoint)
  → InvoicesController creates Invoice + InvoiceItems in-memory
  → Calls InventoryService.DeductSaleAsync (stages Inventory updates in-memory)
  → Single SaveChangesAsync — commits Invoice + InvoiceItems + Inventory + Transactions atomically
  → Returns invoice result
```

---

## Out of Scope

- Supplier tracking
- Low-stock alerts / minimum stock thresholds
- Piece-based (non-kg) tracking
- Stock adjustment UI (enum value reserved for future use)
- Timezone localization beyond UTC storage
