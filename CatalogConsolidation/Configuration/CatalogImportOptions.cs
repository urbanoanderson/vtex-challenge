using Microsoft.Extensions.Logging;

namespace CatalogConsolidation.Configuration;

/// <summary>
/// Defines catalog import and logging settings.
/// </summary>
public sealed class CatalogImportOptions
{
    public const string SectionName = "CatalogImport";

    /// <summary>Gets or sets the input SQLite database path.</summary>
    public string InputDatabasePath { get; set; } = "docs/catalog.sample.db";

    /// <summary>Gets or sets the seller product JSON path.</summary>
    public string ProductEntryJsonPath { get; set; } = "docs/ProductEntry.sample.json";

    /// <summary>
    /// Gets or sets the seller product JSON path using the short input-name alias.
    /// </summary>
    public string InputJsonPath
    {
        get => ProductEntryJsonPath;
        set => ProductEntryJsonPath = value;
    }

    /// <summary>Gets or sets the output SQLite database path.</summary>
    public string OutputDatabasePath { get; set; } = "temp/catalog.output.db";

    /// <summary>Gets or sets the number of complete records per batch.</summary>
    public int BatchSize { get; set; } = 1000;

    /// <summary>Gets or sets whether product names are normalized for matching.</summary>
    public bool NormalizeProductNames { get; set; } = true;

    /// <summary>Gets or sets whether existing catalog products are registered as marketplace seller links.</summary>
    public bool ConsolidateMarketplaceProducts { get; set; } = true;

    /// <summary>Gets or sets the marketplace seller name.</summary>
    public string MarketplaceName { get; set; } = "Marketplace";

    /// <summary>Gets or sets the minimum log level name.</summary>
    public string LogLevel { get; set; } = "Information";

    /// <summary>Gets or sets whether rolling file logging is enabled.</summary>
    public bool EnableFileLogging { get; set; }

    /// <summary>Gets or sets the bounded rolling log file path.</summary>
    public string LogFilePath { get; set; } = "logs/catalog-consolidation-.log";

    /// <summary>Gets or sets the maximum rolling file size in megabytes.</summary>
    public int LogFileMaxMegabytes { get; set; } = 20;

    /// <summary>Gets or sets the number of retained rolling log files.</summary>
    public int LogFileRetainedFiles { get; set; } = 5;

    /// <summary>
    /// Validates this merged configuration.
    /// </summary>
    /// <returns>A list of validation errors.</returns>
    public IReadOnlyList<string> Validate()
    {
        List<string> errors = [];

        if (string.IsNullOrWhiteSpace(InputDatabasePath))
        {
            errors.Add("Input database path is required.");
        }
        else if (!File.Exists(InputDatabasePath))
        {
            errors.Add($"Input database file not found: {InputDatabasePath}");
        }

        if (string.IsNullOrWhiteSpace(ProductEntryJsonPath))
        {
            errors.Add("Input JSON path is required.");
        }
        else if (!File.Exists(ProductEntryJsonPath))
        {
            errors.Add($"Input JSON file not found: {ProductEntryJsonPath}");
        }

        if (string.IsNullOrWhiteSpace(OutputDatabasePath))
        {
            errors.Add("Output database path is required.");
        }

        if (BatchSize <= 0)
        {
            errors.Add("Batch size must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(MarketplaceName))
        {
            errors.Add("Marketplace name is required.");
        }

        if (!Enum.TryParse(LogLevel, ignoreCase: true, out LogLevel parsedLogLevel)
            || parsedLogLevel is Microsoft.Extensions.Logging.LogLevel.None)
        {
            errors.Add("Log level must be Trace, Debug, Information, Warning, Error, or Critical.");
        }

        if (EnableFileLogging)
        {
            if (string.IsNullOrWhiteSpace(LogFilePath))
            {
                errors.Add("Log file path is required when file logging is enabled.");
            }

            if (LogFileMaxMegabytes <= 0)
            {
                errors.Add("Log file maximum megabytes must be greater than zero.");
            }

            if (LogFileRetainedFiles <= 0)
            {
                errors.Add("Log file retained file count must be greater than zero.");
            }
        }

        return errors;
    }
}
