using CatalogConsolidation.Models;

namespace CatalogConsolidation.ImportService.Input;

/// <summary>
/// Defines streaming JSON product-batch reads.
/// </summary>
public interface IJsonProductReader
{
    /// <summary>
    /// Gets validation failures encountered while reading the most recent stream.
    /// </summary>
    IReadOnlyList<ProductEntryValidationException> ValidationErrors { get; }

    /// <summary>
    /// Reads complete product batches from a stream.
    /// </summary>
    /// <param name="input">JSON input stream.</param>
    /// <param name="batchSize">Maximum complete records per batch.</param>
    /// <param name="cancellationToken">Cancellation signal.</param>
    /// <returns>Incremental complete product batches.</returns>
    IAsyncEnumerable<IReadOnlyList<ProductEntry>> ReadBatchesAsync(
        Stream input,
        int batchSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads complete product batches from a JSON file.
    /// </summary>
    /// <param name="filePath">JSON file path.</param>
    /// <param name="batchSize">Maximum complete records per batch.</param>
    /// <param name="cancellationToken">Cancellation signal.</param>
    /// <returns>Incremental complete product batches.</returns>
    IAsyncEnumerable<IReadOnlyList<ProductEntry>> ReadBatchesAsync(
        string filePath,
        int batchSize,
        CancellationToken cancellationToken = default);
}
