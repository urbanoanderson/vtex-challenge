using CatalogConsolidation.Models;

namespace CatalogConsolidation.ImportService.Matching;

/// <summary>
/// Defines canonical product matching behavior.
/// </summary>
public interface ICatalogMatcher
{
    /// <summary>
    /// Finds a canonical product for an incoming seller entry.
    /// </summary>
    /// <param name="entry">Validated seller product entry.</param>
    /// <param name="existingProducts">Existing canonical products.</param>
    /// <param name="cancellationToken">Cancellation signal.</param>
    /// <returns>A match or create decision.</returns>
    Task<CatalogMatchResult> MatchAsync(
        ProductEntry entry,
        IAsyncEnumerable<Product> existingProducts,
        CancellationToken cancellationToken = default);
}
