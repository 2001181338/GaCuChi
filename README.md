# ChickenPOS

A Point of Sale (POS) system for chicken/meat shops built with Blazor WebAssembly and ASP.NET Core (.NET 9). Features include product management, invoicing, scale integration, and receipt printing.

## Tech Stack

- **Frontend:** Blazor WebAssembly (.NET 9)
- **Backend:** ASP.NET Core Web API (.NET 9)
- **Database:** SQL Server (Entity Framework Core)
- **Real-time:** SignalR (scale weight streaming)

## Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9)
- SQL Server (local or remote)

## Getting Started

### 1. Configure the database connection

Edit `ChickenPOS.API/appsettings.json` and set your SQL Server connection string:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=ChickenPOS;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

### 2. Apply database migrations

```bash
cd ChickenPOS.API
dotnet ef database update
```

### 3. Run the API (Terminal 1)

```bash
cd ChickenPOS.API
dotnet run
```

API runs on:
- http://localhost:5130
- https://localhost:7101

### 4. Run the client (Terminal 2)

```bash
cd ChickenPOS.Client
dotnet run
```

Then open your browser at:
- **http://localhost:5197**
- or **https://localhost:7044**

> The browser will open automatically.

## Build

```bash
dotnet build ChickenPOS.sln
```

## Run Tests

```bash
dotnet test ChickenPOS.sln
```

## Project Structure

```
ChickenPOS.sln
├── ChickenPOS.API/           # ASP.NET Core Web API
│   ├── Controllers/          # Products, Invoices, Print, Config
│   ├── Models/               # Product, Invoice, InvoiceItem
│   ├── Services/             # PrintService, ScaleBackgroundService, EscPosBuilder
│   ├── Hubs/                 # ScaleHub (SignalR)
│   ├── Data/                 # AppDbContext (EF Core)
│   └── Migrations/
├── ChickenPOS.Client/        # Blazor WebAssembly frontend
│   └── Services/             # ApiService, ScaleHubService
└── ChickenPOS.API.Tests/     # Unit & integration tests
```

## Features

- **Products** - Manage chicken/meat products with price per kg
- **Invoices** - Create and manage sales invoices
- **Scale Integration** - Real-time weight reading via serial port + SignalR
- **Receipt Printing** - ESC/POS thermal printer support
