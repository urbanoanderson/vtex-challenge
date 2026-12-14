# Phase 1: Project Foundation and Configuration

## Description

Create the runtime foundation for the console application: dependency injection,
configuration options, command-line parsing, logging, and core input/output
models. This phase should produce a runnable application shell that validates
merged configuration but does not yet process the catalog.

## Tasks

- Add required Microsoft.Extensions packages for configuration, DI, logging,
  and console/file logging support.
- Implement `CatalogImportOptions` with paths, batch size,
  `NormalizeProductNames`, `MarketplaceName`, and logging settings.
- Load appsettings defaults and merge command-line overrides.
- Implement `CommandLineOptions`, `ConsoleApplication`, and `ExitCodes`.
- Configure console logging and optional bounded rolling file logging.
- Create `ProductEntry`, `Product`, `SellerProduct`, and `ImportSummary`.
- Register application services in `Program`.

## Files Needed

- `CatalogConsolidation/Program.cs`
- `CatalogConsolidation/appsettings.json`
- `CatalogConsolidation/CatalogConsolidation.csproj`
- `CatalogConsolidation/Configuration/CatalogImportOptions.cs`
- `CatalogConsolidation/CLI/CommandLineOptions.cs`
- `CatalogConsolidation/CLI/ConsoleApplication.cs`
- `CatalogConsolidation/CLI/ExitCodes.cs`
- `CatalogConsolidation/Models/*.cs`
- `CatalogConsolidation.Tests/CLI/ConsoleApplicationTests.cs`
- `CatalogConsolidation.Tests/Models/*.cs` if model validation is implemented

## Completion Criteria

- The app starts and validates merged configuration.
- Appsettings values are available through strongly typed options.
- CLI values override appsettings values.
- Invalid paths or non-positive batch sizes fail before database work.
- Console logs work in every run.
- File logging is optional and uses the configured rolling limits.
- Exit codes are consistent.

## Unit Tests

Test `CatalogImportOptions`, `CommandLineOptions`, and `ConsoleApplication`.
Important cases include:

- Appsettings values used when CLI values are absent.
- CLI values override appsettings values.
- Batch size `1`, valid positive values, zero, negative values, and maximum
  reasonable values.
- Missing input database, missing JSON file, or missing output database path.
- Missing or malformed marketplace name.
- Invalid log level or invalid file logging settings.
- Success, invalid input, database/I/O, and fatal error exit codes.
