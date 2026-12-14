# Catalog Consolidation

[![CI](https://github.com/urbanoanderson/vtex-challenge/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/urbanoanderson/vtex-challenge/actions)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![License: All Rights Reserved](https://img.shields.io/badge/License-All_Rights_Reserved-red.svg)](LICENSE)

A .NET 10 console application that imports seller catalogs into an existing SQLite catalog, consolidates duplicate products, and preserves every seller-to-product relationship.

Built for the VTEX coding assessment from [the original requirements](docs/requirements.pdf).

## Table of Contents

- [What It Does](#what-it-does)
- [Quick Start](#quick-start)
- [Command-Line Options](#command-line-options)
- [Configuration](#configuration)
- [How Imports Work](#how-imports-work)
- [Matching and Database Rules](#matching-and-database-rules)
- [Logging and Exit Codes](#logging-and-exit-codes)
- [Testing](#testing)
- [Project Structure](#project-structure)

## What It Does

A marketplace receives products from multiple sellers. Each seller identifies a product with a seller-scoped GUID, but the marketplace needs one canonical product for equivalent items.

The application:

1. Streams seller entries from JSON in bounded batches.
2. Streams existing SQLite catalog products incrementally.
3. Matches incoming products or creates canonical product rows.
4. Creates seller links with GUID external IDs.
5. Reuses existing rows and links safely when rerun.
6. Reports product, link, duplicate, and failure counts.

Key implementation characteristics:

- Exact normalized matching by name and brand; category is not part of identity.
- Unicode, case, whitespace, and punctuation-aware name normalization.
- Streaming JSON and database reads, with no full catalog materialization.
- Parameterized SQL, batch transactions, foreign keys, and unique constraints.
- Dependency injection and separate input, matching, import, and persistence components.
- Optional console and bounded rolling-file logging.

## Quick Start

Requirements:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- PowerShell or a compatible shell

From the repository root:

```powershell
dotnet restore CatalogConsolidation.sln
dotnet build CatalogConsolidation.sln
dotnet test CatalogConsolidation.Tests/CatalogConsolidation.Tests.csproj

dotnet run --project CatalogConsolidation/CatalogConsolidation.csproj -- `
  --input-json docs/ProductEntry.sample.json `
  --input-db docs/catalog.sample.db `
  --output-db temp/catalog.output.db `
  --batch-size 1000 `
  --normalize-product-names true `
  --consolidate-marketplace-products true `
  --marketplace-name Marketplace
```

This imports [the sample seller entries](docs/ProductEntry.sample.json) into a copy of [the sample catalog](docs/catalog.sample.db).

## Command-Line Options

```powershell
dotnet run --project CatalogConsolidation/CatalogConsolidation.csproj -- [options]
```

| Option | Description |
|---|---|
| `--input-json <path>` | Seller product JSON file |
| `--input-db <path>` | Source SQLite catalog |
| `--output-db <path>` | Target SQLite catalog |
| `--batch-size <count>` | Complete product entries per transaction batch |
| `--normalize-product-names true\|false` | Enable normalized name matching |
| `--consolidate-marketplace-products true\|false` | Register existing catalog products as marketplace seller links |
| `--marketplace-name <name>` | Seller name used for existing catalog products |
| `--log-level <level>` | Trace, Debug, Information, Warning, Error, or Critical |
| `--enable-file-logging true\|false` | Enable rolling file logging |
| `--log-file <path>` | Rolling log file path |
| `--log-file-retained-files <count>` | Retained log file count |

Two positional paths are accepted: `<input-json> <input-db>`. Configuration precedence is:

```text
command line -> appsettings.json -> built-in defaults
```

## Configuration

Defaults are in [CatalogConsolidation/appsettings.json](CatalogConsolidation/appsettings.json). The merged configuration is validated before files or databases are opened.

```json
{
  "CatalogImport": {
    "InputDatabasePath": "docs/catalog.sample.db",
    "ProductEntryJsonPath": "docs/ProductEntry.sample.json",
    "OutputDatabasePath": "temp/catalog.output.db",
    "BatchSize": 1000,
    "NormalizeProductNames": true,
    "ConsolidateMarketplaceProducts": true,
    "MarketplaceName": "Marketplace"
  },
  "Logging": {
    "LogLevel": "Information",
    "EnableFileLogging": false,
    "LogFilePath": "logs/catalog-consolidation-.log",
    "LogFileMaxMegabytes": 20,
    "LogFileRetainedFiles": 5
  }
}
```

## How Imports Work

1. Merge and validate configuration.
2. Copy or open the output SQLite database.
3. Detect and apply the schema migration.
4. Stream existing products and register stable marketplace links.
5. Stream and validate JSON entries in complete batches.
6. Match or create each canonical product inside a batch transaction.
7. Insert or ignore each seller link, then commit the batch.
8. Log batch progress and return aggregate counts.

The input database is not modified unless the input and output paths point to the same file. In-place use is supported but a database copy or backup is recommended.

Each batch commits independently. A database failure rolls back the active batch; earlier committed batches remain in the output database.

Malformed or invalid records are counted and reported by record location and field when possible, allowing valid later records to continue.

## Matching and Database Rules

- `Id`, `SellerName`, and `Name` are required.
- External IDs must be well-formed GUIDs.
- Names match only after exact normalized-name and brand comparison.
- Normalization trims and collapses whitespace, normalizes Unicode and case, and removes insignificant punctuation.
- Category is excluded from duplicate identity because it can vary across sellers.
- New canonical products keep the first accepted entry's brand and category.
- Existing canonical values remain unchanged.
- Matching is exact after normalization, never fuzzy.

The migration keeps `Product.Id` and `SellerProduct.Id` as integer keys. It migrates `SellerProduct.SellerProductId` to text so GUIDs remain compatible. Existing integer IDs are preserved as text.

Unique constraints protect `(SellerName, SellerProductId)` and `(SellerName, ProductId)` relationships. Insert-or-ignore operations and stable marketplace GUIDs make reruns idempotent.

Set `ConsolidateMarketplaceProducts` to `false` to skip adding links for existing
catalog products. This option does not remove marketplace links created by an
earlier run.

## Logging and Exit Codes

Microsoft `ILogger` providers write normal console and optional rolling-file logs. Batch boundaries, aggregate counts, configuration summaries, and errors are logged without product payloads.

File logging is bounded to 20 MB per file and five retained files by default.

| Code | Meaning |
|---:|---|
| `0` | Success |
| `1` | Database or I/O failure |
| `2` | Invalid arguments or input |

## Testing

The solution uses MSTest 4 and Moq:

```powershell
dotnet test CatalogConsolidation.Tests/CatalogConsolidation.Tests.csproj
```

Tests cover normalization, GUID and field validation, batch boundaries, migrations, reruns, foreign keys, duplicate and cross-seller links, rollback behavior, CLI parsing, and exit codes.

Integration tests compose the real migration, repository, JSON reader, matcher, and import service with temporary SQLite databases and in-memory JSON streams.

For manual testing, run `scripts/seed.ps1` to generate `temp/catalog.seed.db` and `temp/ProductEntry.seed.json`, or use the VS Code `seed` task to enter the parameters interactively. Parameters and their defaults are documented in the script.

## Project Structure

```text
CatalogConsolidation/
  Configuration/                 Strongly typed settings
  CLI/                           Argument parsing and console orchestration
  Data/                          SQLite context, migration, repositories
  ImportService/
    Input/                       Streaming JSON reader
    Matching/                    Normalization and catalog matching
  Models/                        Catalog and import models

CatalogConsolidation.Tests/
  Data/
  CLI/
  ImportService/
  IntegrationTests/

.github/
  architecture.md
  workflows/ci.yml

docs/
  requirements.pdf
  catalog.sample.db
  ProductEntry.sample.json
```
