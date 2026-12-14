using CatalogConsolidation.Configuration;

namespace CatalogConsolidation.Data;

/// <summary>
/// Creates and prepares a catalog repository for one import run.
/// </summary>
public interface ICatalogRepositoryFactory
{
    /// <summary>
    /// Copies or opens the output database, applies migration, and registers marketplace products.
    /// </summary>
    /// <param name="options">Merged catalog import options.</param>
    /// <returns>A prepared catalog repository.</returns>
    Task<ICatalogRepository> CreateAsync(
        CatalogImportOptions options,
        CancellationToken cancellationToken = default);
}
