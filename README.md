# Catalog Consolidation

Preliminary implementation for the VTEX coding assessment. The project will
import seller product catalogs, consolidate duplicate products, and preserve
seller-to-product relationships in SQLite.

## Projects

- `CatalogConsolidation` - Console application.
- `CatalogConsolidation.Tests` - Unit and integration tests.

## Quick Commands

```powershell
dotnet build CatalogConsolidation.sln
dotnet test CatalogConsolidation.Tests/CatalogConsolidation.Tests.csproj
dotnet run --project CatalogConsolidation/CatalogConsolidation.csproj
```
