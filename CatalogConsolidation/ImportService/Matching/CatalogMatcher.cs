using CatalogConsolidation.Models;

namespace CatalogConsolidation.ImportService.Matching;

/// <summary>
/// Matches seller entries to canonical products without fuzzy matching.
/// </summary>
public sealed class CatalogMatcher : ICatalogMatcher
{
    private readonly ProductNameNormalizer _normalizer;
    private readonly bool _normalizeProductNames;

    /// <summary>
    /// Creates a catalog matcher.
    /// </summary>
    /// <param name="normalizer">Product name and brand normalizer.</param>
    /// <param name="normalizeProductNames">Whether normalized matching is enabled.</param>
    public CatalogMatcher(
        ProductNameNormalizer normalizer,
        bool normalizeProductNames)
    {
        _normalizer = normalizer ?? throw new ArgumentNullException(nameof(normalizer));
        _normalizeProductNames = normalizeProductNames;
    }

    /// <inheritdoc />
    public async Task<CatalogMatchResult> MatchAsync(
        ProductEntry entry,
        IAsyncEnumerable<Product> existingProducts,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(existingProducts);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Name);

        await foreach (Product product in existingProducts.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (NamesMatch(entry.Name, product.Name)
                && BrandsMatch(entry.Brand, product.Brand))
            {
                return new CatalogMatchResult(product, wasCreated: false);
            }
        }

        return new CatalogMatchResult(matchedProduct: null, wasCreated: true);
    }

    private bool NamesMatch(string incomingName, string existingName)
    {
        if (_normalizeProductNames)
        {
            string incoming = _normalizer.Normalize(incomingName);
            string existing = _normalizer.Normalize(existingName);
            return incoming.Length > 0
                && string.Equals(incoming, existing, StringComparison.Ordinal);
        }

        return string.Equals(
            incomingName.Trim(),
            existingName.Trim(),
            StringComparison.Ordinal);
    }

    private bool BrandsMatch(string? incomingBrand, string? existingBrand)
    {
        if (string.IsNullOrWhiteSpace(incomingBrand)
            || string.IsNullOrWhiteSpace(existingBrand))
        {
            return true;
        }

        if (_normalizeProductNames)
        {
            string incoming = _normalizer.Normalize(incomingBrand);
            string existing = _normalizer.Normalize(existingBrand);
            return incoming.Length > 0
                && string.Equals(incoming, existing, StringComparison.Ordinal);
        }

        return string.Equals(
            incomingBrand.Trim(),
            existingBrand.Trim(),
            StringComparison.OrdinalIgnoreCase);
    }
}
