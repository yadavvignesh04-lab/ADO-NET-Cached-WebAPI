# Custom ADO.NET Data Service with Caching and Web API Endpoints

A sample ASP.NET Web API 2 (.NET Framework 4.8) project using SQL Server, ADO.NET connected/disconnected access, parameterized SQL, transactions, and `MemoryCache`.

## Features
- Product CRUD with `SqlConnection` and `SqlCommand`.
- Read-heavy product listing through `SqlDataAdapter` + `DataSet`.
- Parameterized SQL for all user-supplied values.
- SQL transaction that creates an order and its order items atomically.
- `MemoryCache` for product-list caching with configurable expiration.
- JSON REST endpoints.

## Requirements
- Visual Studio 2019/2022 with ASP.NET and web development workload.
- .NET Framework 4.8 Developer Pack.
- SQL Server / SQL Server Express / LocalDB.

## Setup
1. Create a SQL Server database named `AdoNetServiceDb`.
2. Run `Database/Setup.sql` against that database.
3. Open `AdoNetCachedWebApi.csproj` in Visual Studio.
4. In `Web.config`, update the `DefaultConnection` connection string if required.
5. Restore NuGet packages, build, and run the project.

## Endpoints
| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/products` | List products (DataSet + cache) |
| GET | `/api/products/{id}` | Get one product |
| POST | `/api/products` | Create product |
| PUT | `/api/products/{id}` | Update product |
| DELETE | `/api/products/{id}` | Delete product |
| POST | `/api/orders` | Create order and order items in one transaction |

### Example POST `/api/products`
```json
{
  "name": "Wireless Mouse",
  "description": "Ergonomic USB mouse",
  "price": 799.00,
  "stock": 25
}
```

### Example POST `/api/orders`
```json
{
  "customerName": "Aarav",
  "items": [
    { "productId": 1, "quantity": 2 },
    { "productId": 2, "quantity": 1 }
  ]
}
```

## Cache configuration
In `Web.config`:
```xml
<add key="ProductCacheMinutes" value="5" />
```
The product-list cache is cleared after create, update, or delete so clients do not receive stale list data after writes.

## Design notes
- Connections are opened late and disposed with `using`.
- SQL values are passed through typed parameters; values are never concatenated into SQL.
- `DataAdapter.Fill()` populates a disconnected `DataSet`; the adapter opens/closes a closed connection automatically.
- The order transaction commits only after both the order header and all order items are inserted. Any exception causes rollback.
- This is an educational starter project. In production, add authentication/authorization, centralized logging, DTO validation, paging, and secrets management.
