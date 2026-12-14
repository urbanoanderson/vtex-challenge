# Phase 3: JSON Streaming and Batch Input

## Description

Implement bounded-memory JSON reading and validation for large product-entry
files. Each batch will contain complete `ProductEntry` objects, not fragments
of JSON or whole-seller collections.

## Tasks

- Implement `IJsonProductReader` beside `JsonProductReader`.
- Stream the JSON array with `Utf8JsonReader` or `JsonSerializer` async
  enumeration.
- Convert records to `ProductEntry`.
- Apply `BatchSize` so `1` means one complete object per batch.
- Validate required Id, SellerName, and Name values.
- Report malformed records with record number and field name.
- Preserve a concise batch or record count for the import summary.

## Files Needed

- `CatalogConsolidation/ImportService/Input/IJsonProductReader.cs`
- `CatalogConsolidation/ImportService/Input/JsonProductReader.cs`
- `CatalogConsolidation/Models/ProductEntry.cs`
- `CatalogConsolidation.Tests/ImportService/Input/JsonProductReaderTests.cs`

## Completion Criteria

- Memory usage is bounded by batch size rather than JSON file size.
- Batch size `1` processes one complete JSON object.
- Batch size `1000` produces batches of up to 1000 complete objects.
- Malformed JSON or malformed fields stop with a clear location.
- The reader supports large files and does not expose partial objects.
- Empty and final incomplete batches are handled correctly.

## Unit Tests

Test `JsonProductReader` and `ProductEntry` behavior.
Important cases include:

- Valid batch with one entry and batch size `1`.
- Batch size `2` with exactly two, partial final, and empty batches.
- Missing Id, SellerName, or Name.
- Null optional Brand or Category.
- Malformed JSON and malformed GUID text.
- Whitespace-only required values.
- Empty JSON array.
- Valid maximum-size batch without extra over-allocation.
- Required fields and exact record index in validation errors.

Implemented behavior:
- `JsonProductReader` uses `JsonSerializer.DeserializeAsyncEnumerable<JsonElement>`
  and yields complete `IReadOnlyList<ProductEntry>` batches.
- `ProductEntry.Validate` trims valid text, normalizes GUID text, accepts null
  optional fields, and rejects missing or malformed required fields.
- Validation failures identify one-based record numbers and exact field names.
- Invalid or malformed product-entry records are skipped and accumulated as
  validation failures while later valid records continue to the next batch.
