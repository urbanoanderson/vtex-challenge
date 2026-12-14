using CatalogConsolidation.Configuration;

namespace CatalogConsolidation.Data;

/// <summary>
/// Creates repositories for dynamically selected input and output paths.
/// </summary>
public sealed class CatalogRepositoryFactory : ICatalogRepositoryFactory
{
    /// <inheritdoc />
    public async Task<ICatalogRepository> CreateAsync(
        CatalogImportOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        CatalogDbContext context = new(options.OutputDatabasePath);
        CatalogDbMigration migration = new(context);
        migration.PrepareOutputDatabase(
            options.InputDatabasePath,
            options.OutputDatabasePath);
        migration.Migrate();

        CatalogRepository repository = new(context);
        if (options.ConsolidateMarketplaceProducts)
        {
            await repository.RegisterMarketplaceProductsAsync(
                options.MarketplaceName,
                cancellationToken);
        }
        return repository;
    }
}
