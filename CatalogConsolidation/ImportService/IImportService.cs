using CatalogConsolidation.Configuration;
using CatalogConsolidation.Models;

namespace CatalogConsolidation.ImportService;

/// <summary>
/// Defines catalog import orchestration.
/// </summary>
public interface IImportService
{
    /// <summary>
    /// Imports seller entries into the prepared output catalog.
    /// </summary>
    /// <param name="options">Merged application configuration.</param>
    /// <param name="cancellationToken">Cancellation signal.</param>
    /// <returns>Aggregate import counts.</returns>
    Task<ImportSummary> ImportAsync(
        CatalogImportOptions options,
        CancellationToken cancellationToken = default);
}
