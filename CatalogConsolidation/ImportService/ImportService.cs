using CatalogConsolidation.Configuration;
using CatalogConsolidation.Data;
using CatalogConsolidation.ImportService.Input;
using CatalogConsolidation.ImportService.Matching;
using CatalogConsolidation.Models;
using Microsoft.Extensions.Logging;

namespace CatalogConsolidation.ImportService;

/// <summary>
/// Coordinates streaming JSON batches, matching, and transactional catalog writes.
/// </summary>
public sealed class ImportService : IImportService
{
    private readonly IJsonProductReader _reader;
    private readonly ICatalogMatcher _matcher;
    private readonly ICatalogRepositoryFactory _repositoryFactory;
    private readonly ILogger<ImportService> _logger;

    /// <summary>
    /// Creates an import service.
    /// </summary>
    /// <param name="reader">Streaming JSON reader.</param>
    /// <param name="matcher">Canonical product matcher.</param>
    /// <param name="repositoryFactory">Factory for run-specific catalog repositories.</param>
    /// <param name="logger">Import logger.</param>
    public ImportService(
        IJsonProductReader reader,
        ICatalogMatcher matcher,
        ICatalogRepositoryFactory repositoryFactory,
        ILogger<ImportService> logger)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _matcher = matcher ?? throw new ArgumentNullException(nameof(matcher));
        _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<ImportSummary> ImportAsync(
        CatalogImportOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ProductEntryJsonPath);

        await using FileStream jsonInput = new(
            options.ProductEntryJsonPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);

        return await ImportAsync(options, jsonInput, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ImportSummary> ImportAsync(
        CatalogImportOptions options,
        Stream jsonInput,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(jsonInput);
        if (options.BatchSize <= 0)
        {
            throw new ArgumentException(
                "Batch size must be greater than zero.",
                nameof(options));
        }

        ICatalogRepository repository = await _repositoryFactory.CreateAsync(
            options,
            cancellationToken);

        ImportSummary total = new();
        int batchNumber = 0;

        await foreach (IReadOnlyList<ProductEntry> batch in _reader.ReadBatchesAsync(
            jsonInput,
            options.BatchSize,
            cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            batchNumber++;

            List<CatalogBatchEntry> batchEntries = [];
            List<Product> batchCanonicalProducts = [];

            foreach (ProductEntry entry in batch)
            {
                CatalogMatchResult match = await _matcher.MatchAsync(
                    entry,
                    CombineProductsAsync(
                        batchCanonicalProducts,
                        repository.GetProductsAsync(cancellationToken),
                        cancellationToken),
                    cancellationToken);

                Product? matchedProduct = match.MatchedProduct;
                bool createProduct = match.WasCreated;
                if (createProduct)
                {
                    matchedProduct = new Product
                    {
                        Name = entry.Name!,
                        Brand = entry.Brand,
                        Category = entry.Category
                    };
                    batchCanonicalProducts.Add(matchedProduct);
                }

                batchEntries.Add(new CatalogBatchEntry(
                    entry,
                    matchedProduct,
                    createProduct));
            }

            ImportSummary batchSummary = await repository.ProcessBatchAsync(
                batchEntries,
                cancellationToken);
            batchSummary.ProcessedBatches = 1;
            AddSummary(total, batchSummary);

            _logger.LogInformation(
                "Processed batch {BatchNumber}: processed={Processed}, created={Created}, matched={Matched}, linked={Linked}, skipped={Skipped}",
                batchNumber,
                batchSummary.ProcessedRecords,
                batchSummary.CreatedProducts,
                batchSummary.MatchedProducts,
                batchSummary.LinkedSellers,
                batchSummary.SkippedDuplicates);
        }

        foreach (ProductEntryValidationException validationError in _reader.ValidationErrors)
        {
            total.FailedRecords++;
            _logger.LogWarning(
                "Skipped invalid product entry. Record={RecordNumber}, Field={FieldName}, Error={Error}",
                validationError.RecordNumber,
                validationError.FieldName,
                validationError.Message);
        }

        total.ProcessedBatches = batchNumber;
        _logger.LogInformation(
            "Import complete: batches={Batches}, processed={Processed}, created={Created}, matched={Matched}, linked={Linked}, skipped={Skipped}",
            total.ProcessedBatches,
            total.ProcessedRecords,
            total.CreatedProducts,
            total.MatchedProducts,
            total.LinkedSellers,
            total.SkippedDuplicates);
        return total;
    }

    private static async IAsyncEnumerable<Product> CombineProductsAsync(
        IReadOnlyList<Product> batchProducts,
        IAsyncEnumerable<Product> existingProducts,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (Product product in batchProducts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return product;
        }

        await foreach (Product product in existingProducts.WithCancellation(cancellationToken))
        {
            yield return product;
        }
    }

    private static void AddSummary(ImportSummary total, ImportSummary batch)
    {
        total.CreatedProducts += batch.CreatedProducts;
        total.MatchedProducts += batch.MatchedProducts;
        total.LinkedSellers += batch.LinkedSellers;
        total.SkippedDuplicates += batch.SkippedDuplicates;
        total.FailedRecords += batch.FailedRecords;
        total.ProcessedRecords += batch.ProcessedRecords;
    }
}
