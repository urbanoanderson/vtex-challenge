# Phase 2: SQLite Context and Schema Migration

## Description

Implement safe SQLite preparation and migration. The application will copy or
open the output database, migrate `SellerProduct.SellerProductId` to TEXT,
preserve existing data, and avoid migrating a database that is already current.

## Tasks

- Add `Microsoft.Data.Sqlite`.
- Implement `CatalogDbContext` for parameterized connections and foreign keys.
- Implement `ICatalogRepository` beside `CatalogRepository`.
- Implement `CatalogDbMigration` with schema detection before changes.
- Convert `SellerProduct.SellerProductId` from INTEGER to TEXT.
- Preserve `SellerProduct.Id`, existing product links, and existing external IDs.
- Add unique constraints and indexes for seller/product relationships.
- Support separate input/output paths and the same file used in place.
- Add a copy workflow for separate input and output databases.
- Stream canonical products with `IAsyncEnumerable<Product>` rather than
  loading all products into memory.
- Register marketplace products asynchronously as each product is streamed.

## Files Needed

- `CatalogConsolidation/Data/CatalogDbContext.cs`
- `CatalogConsolidation/Data/CatalogDbMigration.cs`
- `CatalogConsolidation/Data/ICatalogRepository.cs`
- `CatalogConsolidation/Data/CatalogRepository.cs`
- `CatalogConsolidation/CatalogConsolidation.csproj`
- `CatalogConsolidation.Tests/Data/CatalogDbMigrationTests.cs`
- `CatalogConsolidation.Tests/Data/CatalogRepositoryTests.cs`

## Completion Criteria

- The input database is unchanged when input and output paths differ.
- The output database is copied or initialized safely.
- Identical input/output paths modify the file in place.
- Repeated migration on a migrated database makes no duplicate schema changes.
- `SellerProduct.SellerProductId` is TEXT and existing links remain valid.
- Foreign keys, indexes, and uniqueness constraints are active.

## Unit and Integration Tests

Test `CatalogDbMigration` and `CatalogRepository`.
Important cases include:

- Original schema migrates once.
- Migrated schema is detected and skipped.
- Existing seller links are preserved during migration.
- Existing integer external IDs remain readable as text.
- Input/output separate paths preserve the input database.
- Input/output identical paths update the existing file.
- Foreign-key violation is rejected.
- Product reads are streamed without a list containing the complete catalog.
- Empty, single, and multiple product streams are registered safely.
- Duplicate `(SellerName, SellerProductId)` insertion is ignored or rejected
  according to the repository contract.
