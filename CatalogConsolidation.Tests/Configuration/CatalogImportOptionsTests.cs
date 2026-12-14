using CatalogConsolidation.Configuration;

namespace CatalogConsolidation.Tests.Configuration;

/// <summary>
/// Tests catalog import configuration validation.
/// </summary>
[TestClass]
public sealed class CatalogImportOptionsTests
{
    /// <summary>
    /// Verifies marketplace product consolidation defaults to enabled.
    /// </summary>
    [TestMethod]
    [Description("A new catalog import options instance should enable marketplace consolidation.")]
    public void Constructor_DefaultOptions_ConsolidatesMarketplaceProducts()
    {
        CatalogImportOptions options = new();

        Assert.IsTrue(options.ConsolidateMarketplaceProducts);
    }

    /// <summary>
    /// Verifies positive batch boundaries are accepted.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(1000)]
    [DataRow(10000)]
    [Description("A positive batch size should have no batch-size validation error.")]
    public void Validate_PositiveBatchSize_PassesBatchValidation(int batchSize)
    {
        CatalogImportOptions options = CreateOptions();
        options.BatchSize = batchSize;

        IReadOnlyList<string> errors = options.Validate();

        Assert.IsFalse(errors.Any(error => error.Contains("Batch size", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Verifies non-positive batch sizes fail.
    /// </summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [Description("A zero or negative batch size should fail validation.")]
    public void Validate_NonPositiveBatchSize_ReturnsBatchSizeError(int batchSize)
    {
        CatalogImportOptions options = CreateOptions();
        options.BatchSize = batchSize;

        IReadOnlyList<string> errors = options.Validate();

        Assert.IsTrue(errors.Any(error => error.Contains("Batch size", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Verifies missing marketplace names fail.
    /// </summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [Description("A blank marketplace name should fail validation.")]
    public void Validate_BlankMarketplaceName_ReturnsMarketplaceError(string marketplaceName)
    {
        CatalogImportOptions options = CreateOptions();
        options.MarketplaceName = marketplaceName;

        IReadOnlyList<string> errors = options.Validate();

        Assert.IsTrue(errors.Any(error => error.Contains("Marketplace", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Verifies invalid log levels fail.
    /// </summary>
    [TestMethod]
    [Description("An unknown log level should fail validation.")]
    public void Validate_InvalidLogLevel_ReturnsLogLevelError()
    {
        CatalogImportOptions options = CreateOptions();
        options.LogLevel = "Loud";

        IReadOnlyList<string> errors = options.Validate();

        Assert.IsTrue(errors.Any(error => error.Contains("Log level", StringComparison.Ordinal)));
    }

    /// <summary>
    /// Verifies file logging limits must be positive.
    /// </summary>
    [TestMethod]
    [Description("Invalid rolling file limits should fail validation.")]
    public void Validate_InvalidFileLogging_ReturnsFileLoggingErrors()
    {
        CatalogImportOptions options = CreateOptions();
        options.EnableFileLogging = true;
        options.LogFilePath = " ";
        options.LogFileMaxMegabytes = 0;
        options.LogFileRetainedFiles = -1;

        IReadOnlyList<string> errors = options.Validate();

        Assert.IsTrue(errors.Any(error => error.Contains("Log file", StringComparison.Ordinal)));
    }

    private static CatalogImportOptions CreateOptions()
    {
        return new CatalogImportOptions
        {
            InputDatabasePath = "missing-input.db",
            ProductEntryJsonPath = "missing-input.json",
            OutputDatabasePath = "output.db",
            BatchSize = 1,
            MarketplaceName = "Marketplace",
            LogLevel = "Information",
            EnableFileLogging = false
        };
    }
}
