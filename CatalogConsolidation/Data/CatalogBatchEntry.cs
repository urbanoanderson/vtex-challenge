using CatalogConsolidation.Models;

namespace CatalogConsolidation.Data;

/// <summary>
/// Associates one seller entry with a canonical match decision for batch processing.
/// </summary>
public sealed class CatalogBatchEntry
{
    /// <summary>
    /// Creates a catalog batch entry.
    /// </summary>
    /// <param name="entry">Seller product entry.</param>
    /// <param name="matchedProduct">Existing or batch-local canonical product.</param>
    /// <param name="createProduct">Whether the canonical product must be inserted.</param>
    public CatalogBatchEntry(
        ProductEntry entry,
        Product? matchedProduct,
        bool createProduct)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        MatchedProduct = matchedProduct;
        CreateProduct = createProduct;
    }

    /// <summary>Gets the seller product entry.</summary>
    public ProductEntry Entry { get; }

    /// <summary>Gets the matched canonical product, if present.</summary>
    public Product? MatchedProduct { get; }

    /// <summary>Gets whether the canonical product must be created.</summary>
    public bool CreateProduct { get; }
}
