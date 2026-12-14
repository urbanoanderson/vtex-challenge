using CatalogConsolidation.Models;

namespace CatalogConsolidation.Data;

/// <summary>
/// Defines catalog database read and seller-link operations.
/// </summary>
public interface ICatalogRepository
{
    /// <summary>
    /// Reads all canonical products.
    /// </summary>
    /// <returns>The products in the catalog.</returns>
    IAsyncEnumerable<Product> GetProductsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a seller-product link if it does not already exist.
    /// </summary>
    /// <param name="sellerProduct">Seller link to insert.</param>
    /// <returns><see langword="true"/> when a link was inserted.</returns>
    bool InsertSellerProduct(SellerProduct sellerProduct);

    /// <summary>
    /// Registers every existing product with the marketplace seller name.
    /// </summary>
    /// <param name="marketplaceName">Stable marketplace seller name.</param>
    /// <returns>The number of links inserted.</returns>
    Task<int> RegisterMarketplaceProductsAsync(
        string marketplaceName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes a complete import batch in one SQLite transaction.
    /// </summary>
    /// <param name="entries">Matched batch entries.</param>
    /// <param name="cancellationToken">Cancellation signal.</param>
    /// <returns>Counts produced by the committed batch.</returns>
    Task<ImportSummary> ProcessBatchAsync(
        IReadOnlyList<CatalogBatchEntry> entries,
        CancellationToken cancellationToken = default);
}
