using CatalogConsolidation.CLI;

namespace CatalogConsolidation.Tests.CLI;

/// <summary>
/// Tests command-line parsing behavior.
/// </summary>
[TestClass]
public sealed class CommandLineOptionsTests
{
    private const string InputJson = "input.json";
    private const string InputDatabase = "input.db";
    private const string OutputDatabase = "output.db";

    /// <summary>
    /// Verifies positional paths are parsed.
    /// </summary>
    [TestMethod]
    public void Parse_PositionalPaths_ReturnsInputPaths()
    {
        CommandLineOptions options = CommandLineOptions.Parse([InputJson, InputDatabase]);

        Assert.AreEqual(InputJson, options.InputJson);
        Assert.AreEqual(InputDatabase, options.InputDb);
    }

    /// <summary>
    /// Verifies supported overrides are parsed.
    /// </summary>
    [TestMethod]
    public void Parse_NamedOverrides_ReturnsOverrideValues()
    {
        CommandLineOptions options = CommandLineOptions.Parse([
            "--input-json", InputJson,
            "--input-db", InputDatabase,
            "--output-db", OutputDatabase,
            "--batch-size", "1",
            "--normalize-product-names", "false",
            "--consolidate-marketplace-products", "false",
            "--marketplace-name", "Test Market",
            "--log-level", "Debug",
            "--enable-file-logging", "true",
            "--log-file", "logs/test.log",
            "--log-file-retained-files", "3"]);

        Assert.AreEqual(OutputDatabase, options.OutputDb);
        Assert.AreEqual(1, options.BatchSize);
        Assert.IsFalse(options.NormalizeProductNames);
        Assert.IsFalse(options.ConsolidateMarketplaceProducts);
        Assert.AreEqual("Test Market", options.MarketplaceName);
        Assert.IsTrue(options.EnableFileLogging);
        Assert.AreEqual(3, options.LogFileRetainedFiles);
    }

    /// <summary>
    /// Verifies malformed boolean values fail.
    /// </summary>
    [TestMethod]
    public void Parse_InvalidBoolean_ThrowsArgumentException()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            CommandLineOptions.Parse(["--normalize-product-names", "sometimes"]));
    }

    /// <summary>
    /// Verifies malformed marketplace consolidation values fail.
    /// </summary>
    [TestMethod]
    [Description("A malformed consolidate-marketplace-products value should fail parsing.")]
    public void Parse_InvalidConsolidateMarketplaceProducts_ThrowsArgumentException()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            CommandLineOptions.Parse(["--consolidate-marketplace-products", "sometimes"]));
    }

    /// <summary>
    /// Verifies unsupported arguments fail.
    /// </summary>
    [TestMethod]
    public void Parse_UnsupportedArgument_ThrowsArgumentException()
    {
        Assert.ThrowsExactly<ArgumentException>(() =>
            CommandLineOptions.Parse(["--unknown", "value"]));
    }
}
