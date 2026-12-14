using CatalogConsolidation.Models;

namespace CatalogConsolidation.ImportService.Matching;

/// <summary>
/// Describes whether an incoming entry matched or requires a canonical product.
/// </summary>
public sealed class CatalogMatchResult
{
    /// <summary>
    /// Creates a match result.
    /// </summary>
    /// <param name="matchedProduct">The matched product, or null.</param>
    /// <param name="wasCreated">Whether a product should be created.</param>
    public CatalogMatchResult(Product? matchedProduct, bool wasCreated)
    {
        MatchedProduct = matchedProduct;
        WasCreated = wasCreated;
    }

    /// <summary>
    /// Gets the matched canonical product.
    /// </summary>
    public Product? MatchedProduct { get; }

    /// <summary>
    /// Gets whether no canonical product matched.
    /// </summary>
    public bool WasCreated { get; }
}
