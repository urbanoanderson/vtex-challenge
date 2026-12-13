# Copilot Coding Instructions

## Project conventions
- Build a small .NET console application with modern C# and .NET SDK style.
- Prefer clear, testable components over a large `Program.cs`.
- Keep project, namespace, type, method, and file names explicit and consistent.
- Target the repository's chosen LTS .NET SDK; do not add target frameworks or
  packages without a manifest update.

## Implementation guidelines
- Use `Microsoft.Data.Sqlite` for SQLite and `System.Text.Json` for JSON.
- Stream JSON input with `Utf8JsonReader` or `JsonSerializer.DeserializeAsyncEnumerable`;
  never materialize a potentially multi-gigabyte array in memory.
- Process configurable bounded batches and commit each batch transactionally.
- Use parameterized SQL only; never concatenate input into SQL.
- Keep foreign keys enabled and preserve `Product.Id` as the internal key.
- Make imports rerunnable by preventing duplicate `SellerProduct` links.
- Separate parsing, validation, matching, import orchestration, and SQLite data
  access behind small interfaces where that improves testability.

## Data matching
- Treat the seller GUID as an external seller identifier, not a marketplace
  product key.
- Normalize names consistently: trim, collapse whitespace, normalize Unicode,
  and compare case-insensitively.
- Do not introduce fuzzy matching until the product identity rules are explicit.
- Follow the match and conflict policy selected in `temp/plan.txt`.

## Validation and errors
- Validate required fields and report record numbers and field names.
- Make error output and exit codes explicit and consistent.
- Roll back the active batch on database failure; do not silently continue.
- Do not leave success-shaped output or a misleading all-or-nothing claim.

## Testing
- Add focused unit tests for normalization, validation, GUID handling, and
  duplicate behavior.
- Add SQLite integration tests for transactions, reruns, foreign keys, and
  cross-seller links.
- Import a copy of `docs/catalog.sample.db`; never mutate the sample database
  during tests.
- Prefer the smallest test command that covers a change, then run the solution
  build and relevant suite before completion.
