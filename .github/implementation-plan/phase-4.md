# Phase 4: Product Matching and Marketplace Links

## Description

Implement canonical product duplicate detection and the one-time registration
of existing marketplace products. Matching behavior is controlled by
`NormalizeProductNames`.

## Tasks

- Implement `ICatalogMatcher` beside `CatalogMatcher`.
- Implement `ProductNameNormalizer`.
- Match normalized name plus normalized brand when brand is present.
- Keep category out of the primary duplicate key.
- Register every existing product for `MarketplaceName`.
- Generate stable GUID values for marketplace seller links.
- Make marketplace registration rerunnable and duplicate-safe.
- Stream existing products asynchronously during marketplace registration.
- Return clear match/create decisions to `ImportService`.

## Files Needed

- `CatalogConsolidation/ImportService/Matching/ICatalogMatcher.cs`
- `CatalogConsolidation/ImportService/Matching/CatalogMatcher.cs`
- `CatalogConsolidation/ImportService/Matching/ProductNameNormalizer.cs`
- `CatalogConsolidation/Data/ICatalogRepository.cs`
- `CatalogConsolidation/Data/CatalogRepository.cs`
- `CatalogConsolidation.Tests/ImportService/Matching/CatalogMatcherTests.cs`
- `CatalogConsolidation.Tests/ImportService/Matching/ProductNameNormalizerTests.cs`

## Completion Criteria

- Normalization handles case, whitespace, Unicode, and quote or punctuation
  differences when enabled.
- Matching disabled by configuration uses direct name/brand semantics.
- Existing marketplace products receive exactly one stable seller link.
- Rerunning registration does not change GUIDs or duplicate links.
- No fuzzy matching merges unrelated products.
- Duplicate Name and duplicate Id sample scenarios follow the selected rules.

## Unit Tests

Test `ProductNameNormalizer` and `CatalogMatcher`.
Important cases include:

- Extra whitespace and mixed case.
- Unicode and accented name differences.
- Double spaces, quotes, and punctuation.
- Name-only duplicate.
- Name plus brand match.
- Brand null/empty versus known brand.
- Category difference with the same product.
- No match for unrelated names or brands.
- Same seller and external Id repeated twice.
- Same external Id used by two different sellers or products.
- Marketplace registration with zero, one, and multiple existing products.
- Stable marketplace GUID across repeated registration.

Implemented behavior:
- `ProductNameNormalizer` removes Unicode combining marks, case-folds text,
  collapses whitespace, and removes punctuation and quote differences.
- `CatalogMatcher` matches normalized Name and Brand without fuzzy matching.
  A missing Brand on either side does not prevent a Name match.
- Matching returns a matched `Product` or an explicit create decision.
