# Phase 6: Integration Tests for Critical Application Flows

## Description

Add integration tests that exercise the real migration, repository, JSON
reader, product matcher, and import orchestration components together. These
tests use isolated temporary SQLite database files and JSON content supplied
from memory instead of CLI options or physical JSON input/output files.

CLI parsing, application configuration, and console logging are unit-tested
separately and are outside this phase.

## Goals

- Verify critical components work together without mocking application logic.
- Use a fresh temporary SQLite database for every test.
- Supply JSON through `Stream` or `MemoryStream` rather than a JSON file.
- Assert database state and reconciled import summaries, not only method calls.
- Keep integration tests deterministic and independent of external services.
- Prove happy path, rerun, duplicate, malformed-record, foreign-key, and rollback behavior.

## Test Project Structure

Add the following under `CatalogConsolidation.Tests`:

```text
CatalogConsolidation.Tests/
    IntegrationTests/
        CatalogImportIntegrationTests.cs
        CatalogImportTestFixture.cs
```

A single test class is sufficient initially. A fixture class is recommended
when setup becomes larger than test-specific setup.

Do not add a catch-all test class for unrelated CLI, reader, matcher, migration,
and repository behavior. Integration tests should observe complete application
flows while unit tests retain responsibility for individual components.

## Test Infrastructure

Each test creates:

1. An isolated temporary SQLite input database.
2. An isolated temporary SQLite output database or a copy workflow under test.
3. A real `CatalogDbContext`, migration, and repository.
4. A real `JsonProductReader`.
5. A real `CatalogMatcher` and `ProductNameNormalizer`.
6. A real `ImportService`.
7. An `ILogger` implementation that is safe for tests, preferably
   `NullLoggerFactory.Instance`.

Use dependency injection to register and resolve the real components for each
test. The test fixture should expose a per-test service provider and database
path.

The JSON reader's stream overload must be used with `MemoryStream` content.
The CLI and file overload for `JsonProductReader` must not be invoked.

### SQLite Database Choice

Prefer isolated temporary SQLite database files for migration integration
tests. This makes schema migration and connection lifetime behavior as close
as possible to production.

A named shared in-memory SQLite database is acceptable when it is fully
isolated and a keeper connection remains open for the complete test. If adopted,
configure:

- Foreign keys enabled.
- Pooling disabled.
- A unique database name per test.
- One open keeper connection during setup and assertions.
- Explicit cleanup after connections close.

Tests marked `[DoNotParallelize]` may share fixture state, but fresh database
state must be created in `TestInitialize`.

### Repository Factory for Tests

Integration tests should avoid depending on production CLI path selection. If
needed, add or use a repository factory that accepts test options and returns
the real prepared repository for an isolated output database.

The factory must:

- Copy or initialize the input database.
- Apply the migration.
- Register existing marketplace products.
- Return the real repository for import orchestration.

## Required Test Cases

### 1. Existing Product and Different Seller

Setup:

- Input database contains one canonical `Product`.
- JSON contains one valid seller entry matching the product by normalized
  name and brand.

Expected database state:

- `Product` count remains 1.
- Marketplace registration creates one marketplace seller link.
- JSON processing creates one seller link with the supplied SellerName.
- Two distinct seller links exist for the same canonical product.

Expected summary:

- 1 processed record.
- 1 matched product.
- 1 seller link.
- 0 created products.

### 2. Existing Product and New Seller Product

Setup:

- Input database contains one canonical `Product`.
- JSON contains one unrelated valid seller entry.

Expected database state:

- `Product` count becomes 2.
- Marketplace seller link remains for the original product.
- New seller link exists for the newly created product.

Expected summary:

- 1 created product.
- 1 seller link.
- 0 matched products.

### 3. Duplicate Seller Link in a Batch

Setup:

- Input JSON contains the same valid `(SellerName, SellerProductId)` row twice.

Expected database state:

- Only one seller link exists.
- No duplicate canonical product is created for a repeated normalized match.

Expected summary:

- Repeated row is skipped or ignored.
- `SkippedDuplicates` increments once.

### 4. Duplicate Normalized Product in a Batch

Setup:

- Input JSON contains two entries for the same product with minor name
  whitespace, case, punctuation, or Unicode differences.

Expected database state:

- One canonical product is created.
- Both seller external IDs are retained, when their seller identities differ.

This test must also cover two entries from the same seller/external ID pair.
No extra canonical or seller link should be created.

### 5. Malformed Entry Between Valid Entries

Setup:

- Valid JSON entry.
- Invalid GUID entry.
- Valid JSON entry.

Expected database state:

- Both valid entries are processed.
- Invalid entry creates no product or link.

Expected summary:

- Valid entries reconcile in processed counts.
- `FailedRecords` equals 1.

Malformed JSON syntax is not in this test: syntactically invalid JSON remains
a fatal reader error.

### 6. Rerun Idempotency

Setup:

- One or more valid JSON entries.
- Run the integration import twice against the same output database.

Expected:

- Canonical product counts do not increase on rerun.
- Seller link counts do not increase on rerun.
- Marketplace stable external IDs remain stable.
- Second-run insert counts reflect duplicate skips.

### 7. Foreign-Key Enforcement

Setup:

- Create or select a batch that would attempt to insert a seller link for a
  missing canonical product or invoke the repository with an invalid product ID.

Expected:

- `SqliteException` or the repository contract's documented exception occurs.
- No orphaned seller link is committed.
- Foreign keys remain enabled.

### 8. Batch Rollback

Setup:

- One batch contains a valid product/link followed by a database failure or
  invalid seller link.

Expected:

- Entire active batch rolls back.
- No product or seller link from the batch remains.
- Previously committed batches remain unchanged.

Database failures in later batches must not roll back earlier committed batches.

### 9. Empty and Final Partial Batch

Setup:

- Empty JSON array.
- Or a partial batch with fewer entries than `BatchSize`.

Expected:

- Empty JSON returns a zero summary and creates no seller links.
- Final partial batch is processed once.
- Summary counts reconcile.

### 10. Marketplace Registration Plus JSON Import

Setup:

- Input database contains existing products.
- JSON includes one match, one duplicate, and one unrelated new product.

Expected:

- Existing products have exactly one marketplace link each.
- JSON matches or creates canonical products as defined.
- Valid seller links are retained.
- Rerun adds no duplicate links.

### 11. Marketplace Consolidation Disabled

Setup:

- Input database contains existing products.
- JSON contains a matching seller entry.
- `ConsolidateMarketplaceProducts` is false.

Expected:

- No marketplace links are created for existing products.
- JSON seller links are still created normally.
- Disabling consolidation does not delete marketplace links that already exist.

## Summary Count Rules

Integration assertions should reconcile:

- `ProcessedRecords`
- `CreatedProducts`
- `MatchedProducts`
- `LinkedSellers`
- `SkippedDuplicates`
- `FailedRecords`
- `ProcessedBatches`

Database state must remain consistent with these values. Counts represent
import actions, while rerun duplicate links may also affect existing database
rows.

## Assertions

Use direct database assertions for critical state:

- `SELECT COUNT(*) FROM Product`
- `SELECT COUNT(*) FROM SellerProduct`
- `(SellerName, SellerProductId)` uniqueness.
- `(SellerName, ProductId)` uniqueness.
- External ID text type.
- Foreign-key enforcement.
- Stable marketplace external IDs across reruns.
- Existing product links preserved after migration.

Avoid assertions based only on log text or in-memory object state.

## Test Isolation

- `[DoNotParallelize]` is recommended for integration test classes.
- Create a new fixture and database for each test.
- Delete temporary files in `TestCleanup`.
- Close and dispose all SQLite connections and streams.
- Do not share mutable `ProductEntry` or service instances between tests.
- Do not use wall-clock time or external network/file fixtures.

JSON content may use `MemoryStream`; this is the only file-like input in
integration tests.

## Dependency Injection

Register real implementations in a test `ServiceCollection`:

- `IJsonProductReader -> JsonProductReader`
- `ICatalogMatcher -> CatalogMatcher`
- `IImportService -> ImportService`
- `ICatalogRepositoryFactory -> test or production repository factory`
- `CatalogMatcher` dependencies
- `ILoggerFactory` and `ILogger<T>`

Mock no critical application component in integration tests.

## Completion Criteria

- Integration tests run under `CatalogConsolidation.Tests`.
- Tests use isolated SQLite databases and JSON streams.
- No integration test invokes CLI or opens a real JSON file.
- Existing products, new products, seller links, and reruns are validated.
- Malformed entries skip and later valid entries continue.
- Batch rollback and foreign-key behavior are validated.
- Summary counts reconcile with database state.
- Full unit and integration test suite passes.

## Unit Test References

Existing unit suites remain applicable for:

- `CatalogImportOptions`
- `CommandLineOptions`
- `ConsoleApplication`
- `CatalogDbMigration`
- `CatalogRepository`
- `JsonProductReader`
- `ProductEntry`
- `ProductNameNormalizer`
- `CatalogMatcher`
- `ImportService`

Add no mock-driven duplicate coverage for behavior already proven by integration
tests.
