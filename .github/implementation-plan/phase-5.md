# Phase 5: Batch Import, Progress, and Final Validation

## Description

Complete import orchestration, bounded SQLite batch transactions, summary
counts, logging, and end-to-end console behavior.

## Tasks

- Implement `IImportService` beside `ImportService`.
- Read batches from `JsonProductReader`.
- Send each batch through `CatalogMatcher`.
- Insert or reuse canonical products and seller links transactionally.
- Create stable seller links for external JSON GUID values.
- Update `ImportSummary` for created, matched, linked, skipped, and failed rows.
- Log progress at batch boundaries with Microsoft.Extensions.Logging.
- Copy or update the output database according to the configured paths.
- Add final README and usage documentation.

## Files Needed

- `CatalogConsolidation/ImportService/IImportService.cs`
- `CatalogConsolidation/ImportService/ImportService.cs`
- `CatalogConsolidation/Models/ImportSummary.cs`
- `CatalogConsolidation/Data/CatalogRepository.cs`
- `CatalogConsolidation/CLI/ConsoleApplication.cs`
- `CatalogConsolidation/README.md`
- `CatalogConsolidation.Tests/ImportService/ImportServiceTests.cs`
- `CatalogConsolidation.Tests/Data/CatalogRepositoryTests.cs`
- `CatalogConsolidation.Tests/CLI/ConsoleApplicationTests.cs`

## Completion Criteria

- The sample JSON imports into a copy of the sample database.
- Duplicate products are not duplicated in `Product`.
- Valid seller links are retained.
- Rerunning the import is idempotent.
- A batch rollback leaves that batch unchanged.
- Memory use is bounded by batch size.
- Canonical database product reads use async streaming and do not load the
  complete catalog into memory.
- Fatal errors return the documented non-zero exit codes.
- Console output and logs contain reconciled summary counts.

## Unit and End-to-End Tests

Test `ImportService`, `CatalogRepository`, and `ConsoleApplication`.
Important cases include:

- Empty JSON file or empty batch.
- Batch size `1`, `2`, default `1000`, and a partial final batch.
- New product and new seller link.
- Existing product and new seller link.
- Same seller/product repeated in a file.
- Same external GUID assigned to conflicting seller rows.
- Marketplace existing-product registration plus JSON seller links.
- Database failure in a batch and rollback.
- I/O failure, malformed JSON, and invalid CLI configuration.
- Rerun with no duplicate products or seller links.
- Summary counts reconcile with database rows.
- End-to-end sample import and output database copy validation.

Implemented behavior:
- `IImportService`/`ImportService` coordinate the JSON reader, matcher,
  repository batch writes, summary aggregation, and batch-boundary logging.
- `CatalogRepository.ProcessBatchAsync` processes a complete batch in one
  SQLite transaction and rolls it back on database or validation failure.
- Malformed product entries are skipped at the JSON-reader boundary and
  reported through warning logs and `ImportSummary.FailedRecords`; processing
  continues. Malformed JSON syntax remains fatal.
