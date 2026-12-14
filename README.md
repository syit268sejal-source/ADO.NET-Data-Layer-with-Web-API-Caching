# Custom ADO.NET Data Service with Caching

Run:
1. Execute `Database/schema.sql` in SQL Server (LocalDB/Express works).
2. Edit `ConnectionStrings:Default` in `appsettings.json`.
3. `dotnet run`, then open `/swagger`.

| Requirement | Where |
|---|---|
| Connected CRUD, parameterized | `ProductRepository` Get/Create/Update/Delete |
| Disconnected (SqlDataAdapter + DataSet) | `ProductRepository.GetCatalogReport` |
| Transaction (Orders, OrderItems, Products) | `ProductRepository.PlaceOrderAsync` |
| REST endpoints (JSON) | `ProductsController` (7 endpoints) |
| Configurable cache | `CachedCatalog` + `Cache:*` in appsettings |
