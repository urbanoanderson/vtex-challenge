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

## Phase 1 CLI Overrides

```powershell
dotnet run --project CatalogConsolidation/CatalogConsolidation.csproj -- `
  --input-json docs/ProductEntry.sample.json `
  --input-db docs/catalog.sample.db `
  --output-db temp/catalog.output.db `
  --batch-size 1000 `
  --normalize-product-names true `
  --marketplace-name Marketplace
```

Positional paths are also accepted in this order: input JSON, then input database.

## Database Processing

Existing catalog products are streamed asynchronously from SQLite during
marketplace registration. The application does not materialize the complete
Product table in memory.

## Product Matching

Canonical matching uses normalized Name plus Brand when both values are
available. Normalization handles Unicode accents, case, whitespace, and
insignificant punctuation. Category is not part of the duplicate identity,
and matching is never fuzzy.

## Import Summary

Each run reports processed records, created products, matched products,
created seller links, skipped duplicates, failed records, and completed batches.
Malformed product entries are logged and skipped while valid later entries
continue processing.

The application uses dependency injection for console, logging, import
orchestration, repository, and matcher dependencies. User-facing status and
errors are emitted through `Microsoft.Extensions.Logging`.
