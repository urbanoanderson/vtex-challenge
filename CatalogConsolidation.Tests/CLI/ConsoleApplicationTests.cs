using CatalogConsolidation.CLI;
using CatalogConsolidation.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using CatalogConsolidation.ImportService;
using CatalogConsolidation.Models;
using Moq;

namespace CatalogConsolidation.Tests.CLI;

/// <summary>
/// Tests console configuration merging and exit behavior.
/// </summary>
[TestClass]
public sealed class ConsoleApplicationTests
{
    private const string AppInputDatabase = "app-input.db";
    private const string AppInputJson = "app-input.json";
    private const string AppOutputDatabase = "app-output.db";
    private const string CliOutputDatabase = "cli-output.db";

    /// <summary>
    /// Verifies appsettings values are used when no override exists.
    /// </summary>
    [TestMethod]
    [Description("Without CLI overrides, appsettings values should be returned.")]
    public void MergeOptions_NoOverrides_ReturnsAppsettingsValues()
    {
        ConsoleApplication application = CreateApplication();

        CatalogImportOptions options = application.MergeOptions(new CommandLineOptions());

        Assert.AreEqual(AppInputDatabase, options.InputDatabasePath);
        Assert.AreEqual(AppInputJson, options.ProductEntryJsonPath);
        Assert.AreEqual(AppOutputDatabase, options.OutputDatabasePath);
        Assert.AreEqual(25, options.BatchSize);
        Assert.IsTrue(options.NormalizeProductNames);
        Assert.IsTrue(options.ConsolidateMarketplaceProducts);
        Assert.AreEqual("App Marketplace", options.MarketplaceName);
    }

    /// <summary>
    /// Verifies command-line values override appsettings.
    /// </summary>
    [TestMethod]
    [Description("CLI overrides should replace matching appsettings values.")]
    public void MergeOptions_CliOverrides_ReturnsCliValues()
    {
        ConsoleApplication application = CreateApplication();
        CommandLineOptions cliOptions = new()
        {
            OutputDb = CliOutputDatabase,
            BatchSize = 1,
            NormalizeProductNames = false,
            ConsolidateMarketplaceProducts = false,
            MarketplaceName = "Cli Marketplace"
        };

        CatalogImportOptions options = application.MergeOptions(cliOptions);

        Assert.AreEqual(CliOutputDatabase, options.OutputDatabasePath);
        Assert.AreEqual(1, options.BatchSize);
        Assert.IsFalse(options.NormalizeProductNames);
        Assert.IsFalse(options.ConsolidateMarketplaceProducts);
        Assert.AreEqual("Cli Marketplace", options.MarketplaceName);
    }

    /// <summary>
    /// Verifies unsupported CLI arguments return invalid input.
    /// </summary>
    [TestMethod]
    [Description("Malformed CLI input should return invalid-argument exit code.")]
    public void Run_InvalidArguments_ReturnsInvalidInput()
    {
        ConsoleApplication application = CreateApplication();

        int exitCode = application.Run(["--unknown"]);

        Assert.AreEqual(ExitCodes.InvalidArguments, exitCode);
    }

    /// <summary>
    /// Verifies the import service dependency cannot be null.
    /// </summary>
    [TestMethod]
    [Description("A null import service dependency should fail at construction.")]
    public void Constructor_NullImportService_ThrowsArgumentNullException()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        ILogger<ConsoleApplication> logger = NullLogger<ConsoleApplication>.Instance;
        ILoggerFactory loggerFactory = NullLoggerFactory.Instance;

        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new ConsoleApplication(
                configuration,
                logger,
                loggerFactory,
                importService: null!));
    }

    private static ConsoleApplication CreateApplication()
    {
        Dictionary<string, string?> values = new()
        {
            ["CatalogImport:InputDatabasePath"] = AppInputDatabase,
            ["CatalogImport:ProductEntryJsonPath"] = AppInputJson,
            ["CatalogImport:OutputDatabasePath"] = AppOutputDatabase,
            ["CatalogImport:BatchSize"] = "25",
            ["CatalogImport:NormalizeProductNames"] = "true",
            ["CatalogImport:ConsolidateMarketplaceProducts"] = "true",
            ["CatalogImport:MarketplaceName"] = "App Marketplace",
            ["Logging:LogLevel"] = "Information",
            ["Logging:EnableFileLogging"] = "false",
            ["Logging:LogFilePath"] = "logs/test-.log",
            ["Logging:LogFileMaxMegabytes"] = "20",
            ["Logging:LogFileRetainedFiles"] = "5"
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        ILogger<ConsoleApplication> logger = NullLogger<ConsoleApplication>.Instance;
        ILoggerFactory loggerFactory = NullLoggerFactory.Instance;
        Mock<IImportService> importService = new();
        importService
            .Setup(instance => instance.ImportAsync(
                It.IsAny<CatalogImportOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ImportSummary());
        return new ConsoleApplication(configuration, logger, loggerFactory, importService.Object);
    }
}
