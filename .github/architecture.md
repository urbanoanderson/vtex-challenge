# Catalog Consolidation Architecture

## Purpose

The console application imports seller products from a JSON file into a SQLite
catalog. It consolidates duplicate products, preserves seller-to-product links,
and writes the result to an output database.

## Project Structure

- `CatalogConsolidation` - Console application.
- `CatalogConsolidation.Tests` - MSTest unit and integration tests.
- `Configuration` - Strongly typed application settings.
- `Models` - Product input and database/import result types.
- `Data` - SQLite context, migrations, and repository operations.
- `ImportService` - Import orchestration, JSON input, and product matching.
- `ImportService/Input` - Streaming JSON reader and validation.
- `ImportService/Matching` - Name normalization and duplicate matching.
- `CLI` - Command-line parsing, console output, and exit codes.

Interfaces are kept beside their implementations.

## Configuration

`appsettings.json` provides defaults for:

- Input database path
- Product entry JSON path
- Output database path
- Batch size
- Product-name normalization
- Marketplace name
- Log level and optional file logging

Command-line options override matching appsettings values:

- `--input-json`
- `--input-db`
- `--output-db`
- `--batch-size`
- `--normalize-product-names true|false`
- `--consolidate-marketplace-products true|false`
- `--marketplace-name`
- `--log-level`
- `--enable-file-logging true|false`
- `--log-file`
- `--log-file-retained-files`

Precedence is command line, appsettings, then built-in defaults. Configuration
must be validated before opening databases or reading JSON.

## Database and Migration

`Product.Id` remains the internal integer primary key.

The output copy's `SellerProduct.SellerProductId` column is migrated from
INTEGER to TEXT so it can store GUID values. `SellerProduct.Id` remains the
integer primary key. Migration must preserve existing product links and foreign
keys and add indexes and unique constraints as required.

The migration skips databases that already have the migrated schema. Existing
integer external Id values are preserved as text. If input and output paths are
the same file, the application modifies that file in place; a backup is
recommended.

## Import Flow

1. `Program` creates dependency injection and starts `ConsoleApplication`.
   `ConsoleApplication` receives `IImportService`, configuration, and logging
   dependencies through constructor injection. It does not construct the import
   workflow or write directly to the console.
2. `ConsoleApplication` loads appsettings and applies CLI overrides.
3. Microsoft `ILogger` providers are configured. Console logging is always
   enabled. File logging is optional and should use rolling 20 MB files,
   retaining five files, for about 100 MB maximum.
4. `CatalogDbContext` and `CatalogDbMigration` prepare the output database.
5. `CatalogRepository` registers every existing `Product` under
   `MarketplaceName` in `SellerProduct`. Marketplace links use stable GUID
   values and must not change on rerun. Product rows are read through
   `IAsyncEnumerable<Product>` so catalog memory remains bounded.
   Registration is skipped when `ConsolidateMarketplaceProducts` is false.
6. `JsonProductReader` streams the JSON array incrementally.
7. `BatchSize` is the number of complete `ProductEntry` objects in one batch.
   For example, `1` processes one seller product per batch and `1000` processes
   one thousand. The default is 1000.
   `JsonProductReader` streams JSON array elements incrementally and yields
   complete batches only, without materializing the complete input file.
8. `CatalogMatcher` finds or creates a canonical product. When
   `NormalizeProductNames` is true, names are trimmed, case-normalized,
   Unicode-normalized, and insignificant punctuation is removed. Matching uses
   normalized name plus brand when brand is available.
   The matcher uses exact normalized keys only and does not perform fuzzy
   matching. Category is excluded from duplicate identity.
9. `CatalogRepository` processes each batch in a SQLite transaction, then
   inserts or ignores `SellerProduct` links using parameterized SQL.
   A batch failure rolls back all products and links created in that batch.
10. `ImportService` updates `ImportSummary`, reports batch progress, and
    continues until the JSON is complete.

Use insert-or-ignore and unique constraints for rerun safety. Batch transactions
keep memory bounded but partial batches may remain committed after a later
failure.

Canonical database products are also streamed with `IAsyncEnumerable<Product>`;
marketplace registration consumes one row at a time rather than building a
complete product list.

## Logging

Use `Microsoft.Extensions.Logging` throughout the application. The normal
level is `Information`; use `Debug` only for temporary diagnostics.

- Log at batch boundaries rather than for every product.
- Include configuration summaries, batch numbers, import counts, and errors.
- Do not log full product payloads or sensitive catalog data.
- Keep file logs bounded by size and retained-file count.

## Error Handling

- Validate merged configuration before database or file processing.
- Report malformed records with record number and field name.
- Skip malformed or invalid product records, log them, count them in
  `ImportSummary.FailedRecords`, and continue with later records.
- Roll back only the active batch on a database failure.
- Stop on fatal input or database errors and do not continue silently.
- Print a short success summary or clear fatal error.
- Return `0` for success, `2` for invalid arguments/input, and `1` for
  database or I/O failure.

## Testing

Use MSTest and Moq. Test normalization, validation, GUID handling, duplicate
IDs, duplicate file rows, batch boundaries, migrations, reruns, foreign keys,
rollback, cross-seller links, CLI parsing, and exit codes.

Integration tests belong in `CatalogConsolidation.Tests/IntegrationTests`.
They compose real migration, repository, JSON reader, matcher, and import
components with isolated temporary SQLite databases and JSON streams. CLI,
real JSON files, and real output database file paths remain outside integration
tests. Integration tests assert database state and summary counts while unit
tests retain responsibility for isolated component behavior.
