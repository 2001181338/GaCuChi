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

- All quantities are in **kg** (decimal, 3 decimal places) — no piece-based tracking needed.
- Sales that exceed available stock are **allowed** (stock may go negative).
- Stock-in records only **quantity and date** — no supplier tracking.
- Architecture: **Option B — Separate Inventory table + Transaction Log** (materialized balance with full audit trail).

---

## Database Schema

### `Inventory` table
One row per product. Holds the materialized (pre-computed) current stock.

| Column | Type | Notes |
|---|---|---|
| `Id` | int, PK | |
| `ProductId` | int, FK → Products | Unique — one row per product |
| `CurrentStockKg` | decimal(10,3) | Can go negative |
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
- An `Inventory` row is created on first stock-in if it does not yet exist for a product.

---

## Backend Architecture

### New files

```
ChickenPOS.API/
  Models/
    Inventory.cs
    InventoryTransaction.cs
    InventoryTransactionType.cs     ← enum: StockIn, Sale, Adjustment
  Services/
    IInventoryService.cs
    InventoryService.cs
  Controllers/
    InventoryController.cs
```

### `InventoryService` methods

| Method | Description |
|---|---|
| `StockInAsync(productId, quantityKg, note)` | Upserts `Inventory.CurrentStockKg` and logs a `StockIn` transaction atomically |
| `DeductSaleAsync(invoiceId, items)` | Deducts each item's weight from `Inventory` and logs a `Sale` transaction per item |
| `GetAllStockAsync()` | Returns all products with their current stock |
| `GetTransactionHistoryAsync()` | Returns full transaction log, newest first |
| `GetTodaySummaryAsync()` | Sums `Sale` transactions for today, grouped by product |

### API endpoints

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/inventory` | Current stock for all products |
| `POST` | `/inventory/stock-in` | Record a stock-in event |
| `GET` | `/inventory/transactions` | Full transaction history |
| `GET` | `/inventory/today-summary` | Today's sales totals |

### Integration with existing code

`InvoicesController.CreateInvoice` calls `IInventoryService.DeductSaleAsync` within the same EF Core save operation — a single atomic DB transaction ensures `Inventory`, `InventoryTransaction`, and `Invoice` rows are always consistent.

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
| **TonKho** | `/ton-kho` | Table of all products with current stock (kg). Negative stock highlighted in red. |
| **NhapKho** | `/nhap-kho` | Form: product dropdown + kg input + optional note. Submits to `POST /inventory/stock-in`. Shows success/error feedback. |
| **LichSuTonKho** | `/lich-su-ton-kho` | Paginated table: Date, Product, Type (Nhập/Bán/Điều chỉnh), ±Quantity (kg), Note. Newest first. |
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
  → InventoryService.StockInAsync
  → Upsert Inventory.CurrentStockKg + INSERT InventoryTransaction (type=StockIn)
  → Committed as one DB transaction

Sale (existing flow, extended):
  User prints invoice on BanHang page
  → POST /invoices (existing)
  → InvoicesController calls InventoryService.DeductSaleAsync
  → UPDATE Inventory.CurrentStockKg + INSERT InventoryTransaction per item (type=Sale, ReferenceId=invoiceId)
  → All committed as one DB transaction (Invoice + Inventory + Transactions)
```

---

## Out of Scope

- Supplier tracking
- Low-stock alerts
- Piece-based (non-kg) tracking
- Stock adjustments UI (type exists in enum for future use)
