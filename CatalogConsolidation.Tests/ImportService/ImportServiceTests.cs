using CatalogConsolidation.Configuration;
using CatalogConsolidation.Data;
using CatalogConsolidation.ImportService;
using CatalogConsolidation.ImportService.Input;
using CatalogConsolidation.ImportService.Matching;
using CatalogConsolidation.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ImportServiceImplementation = CatalogConsolidation.ImportService.ImportService;

namespace CatalogConsolidation.Tests.ImportService;

/// <summary>
/// Tests batch import orchestration and summary aggregation.
/// </summary>
[TestClass]
public sealed class ImportServiceTests
{
    private const string JsonPath = "products.json";
    private const int BatchSize = 2;

    /// <summary>
    /// Verifies an empty reader produces a zero summary.
    /// </summary>
    [TestMethod]
    [Description("An empty JSON input should produce no batches and a zero summary.")]
    public async Task ImportAsync_EmptyBatches_ReturnsZeroSummary()
    {
        Mock<IJsonProductReader> reader = CreateReader([]);
        Mock<ICatalogMatcher> matcher = new();
        Mock<ICatalogRepository> repository = new();
        ImportServiceImplementation service = CreateService(reader, matcher, repository);

        await using MemoryStream json = CreateJsonStream("[]");
        ImportSummary summary = await service.ImportAsync(CreateOptions(), json);

        Assert.AreEqual(0, summary.ProcessedRecords);
        Assert.AreEqual(0, summary.ProcessedBatches);
        Assert.AreEqual(0, summary.CreatedProducts);
        repository.Verify(
            instance => instance.ProcessBatchAsync(
                It.IsAny<IReadOnlyList<CatalogBatchEntry>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>
    /// Verifies one batch is matched and processed.
    /// </summary>
    [TestMethod]
    [Description("A valid batch should be sent once through matching and repository processing.")]
    public async Task ImportAsync_ValidBatch_ProcessesAndAggregatesSummary()
    {
        ProductEntry entry = CreateEntry("a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d", "Seller", "Product");
        Mock<IJsonProductReader> reader = CreateReader([[entry]]);
        Mock<ICatalogMatcher> matcher = new();
        matcher.Setup(instance => instance.MatchAsync(
                entry,
                It.IsAny<IAsyncEnumerable<Product>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CatalogMatchResult(matchedProduct: null, wasCreated: true));

        Mock<ICatalogRepository> repository = new();
        repository.Setup(instance => instance.GetProductsAsync(It.IsAny<CancellationToken>()))
            .Returns(GetProductsAsync());
        ImportSummary batchSummary = new()
        {
            ProcessedRecords = 1,
            ProcessedBatches = 1,
            CreatedProducts = 1,
            LinkedSellers = 1
        };
        repository.Setup(instance => instance.ProcessBatchAsync(
                It.IsAny<IReadOnlyList<CatalogBatchEntry>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(batchSummary);
        ImportServiceImplementation service = CreateService(reader, matcher, repository);

        await using MemoryStream json = CreateJsonStream("[]");
        ImportSummary summary = await service.ImportAsync(CreateOptions(), json);

        Assert.AreEqual(1, summary.ProcessedRecords);
        Assert.AreEqual(1, summary.ProcessedBatches);
        Assert.AreEqual(1, summary.CreatedProducts);
        Assert.AreEqual(1, summary.LinkedSellers);
        repository.Verify(
            instance => instance.ProcessBatchAsync(
                It.Is<IReadOnlyList<CatalogBatchEntry>>(batch => batch.Count == 1),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies partial final batches are processed.
    /// </summary>
    [TestMethod]
    [Description("A partial final batch should still be processed and counted.")]
    public async Task ImportAsync_PartialFinalBatch_AggregatesProcessedRecords()
    {
        ProductEntry first = CreateEntry("a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d", "Seller", "One");
        ProductEntry second = CreateEntry("b2c3d4e5-f6a7-4b5c-9d0e-1f2a3b4c5d6e", "Seller", "Two");
        Mock<IJsonProductReader> reader = CreateReader([[first, second]]);
        Mock<ICatalogMatcher> matcher = new();
        matcher.Setup(instance => instance.MatchAsync(
                It.IsAny<ProductEntry>(),
                It.IsAny<IAsyncEnumerable<Product>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CatalogMatchResult(matchedProduct: null, wasCreated: true));
        Mock<ICatalogRepository> repository = new();
        repository.Setup(instance => instance.GetProductsAsync(It.IsAny<CancellationToken>()))
            .Returns(GetProductsAsync());
        repository.Setup(instance => instance.ProcessBatchAsync(
                It.IsAny<IReadOnlyList<CatalogBatchEntry>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ImportSummary
            {
                ProcessedRecords = 2,
                ProcessedBatches = 1,
                CreatedProducts = 2,
                LinkedSellers = 2
            });
        ImportServiceImplementation service = CreateService(reader, matcher, repository);

        await using MemoryStream json = CreateJsonStream("[]");
        ImportSummary summary = await service.ImportAsync(CreateOptions(), json);

        Assert.AreEqual(2, summary.ProcessedRecords);
        Assert.AreEqual(2, summary.CreatedProducts);
        Assert.AreEqual(1, summary.ProcessedBatches);
    }

    /// <summary>
    /// Verifies reader batch size is passed through.
    /// </summary>
    [TestMethod]
    [Description("The configured batch size should be passed to the JSON reader.")]
    public async Task ImportAsync_ConfiguredBatchSize_PassesBatchSize()
    {
        Mock<IJsonProductReader> reader = CreateReader([]);
        Mock<ICatalogMatcher> matcher = new();
        Mock<ICatalogRepository> repository = new();
        ImportServiceImplementation service = CreateService(reader, matcher, repository);
        CatalogImportOptions options = CreateOptions();

        await using MemoryStream json = CreateJsonStream("[]");
        await service.ImportAsync(options, json);

        reader.Verify(
            instance => instance.ReadBatchesAsync(
                It.IsAny<Stream>(),
                BatchSize,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// Verifies reader validation failures are counted and do not stop valid batches.
    /// </summary>
    [TestMethod]
    [Description("Validation failures should increment FailedRecords while valid batches continue.")]
    public async Task ImportAsync_ValidationErrorAndValidBatch_CountsFailureAndProcessesValidEntry()
    {
        ProductEntry entry = CreateEntry("a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d", "Seller", "Product");
        Mock<IJsonProductReader> reader = CreateReader([[entry]]);
        reader.SetupGet(instance => instance.ValidationErrors)
            .Returns([
                new ProductEntryValidationException(
                    93,
                    "Id",
                    "The Id field must be a valid non-empty GUID.")
            ]);
        Mock<ICatalogMatcher> matcher = new();
        matcher.Setup(instance => instance.MatchAsync(
                entry,
                It.IsAny<IAsyncEnumerable<Product>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CatalogMatchResult(matchedProduct: null, wasCreated: true));
        Mock<ICatalogRepository> repository = new();
        repository.Setup(instance => instance.GetProductsAsync(It.IsAny<CancellationToken>()))
            .Returns(GetProductsAsync());
        repository.Setup(instance => instance.ProcessBatchAsync(
                It.IsAny<IReadOnlyList<CatalogBatchEntry>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ImportSummary
            {
                ProcessedRecords = 1,
                ProcessedBatches = 1,
                LinkedSellers = 1
            });
        ImportServiceImplementation service = CreateService(reader, matcher, repository);

        await using MemoryStream json = CreateJsonStream("[]");
        ImportSummary summary = await service.ImportAsync(CreateOptions(), json);

        Assert.AreEqual(1, summary.FailedRecords);
        Assert.AreEqual(1, summary.ProcessedRecords);
        Assert.AreEqual(1, summary.LinkedSellers);
    }

    private static ImportServiceImplementation CreateService(
        Mock<IJsonProductReader> reader,
        Mock<ICatalogMatcher> matcher,
        Mock<ICatalogRepository> repository)
    {
        Mock<ICatalogRepositoryFactory> repositoryFactory = new();
        repositoryFactory.Setup(instance => instance.CreateAsync(
                It.IsAny<CatalogImportOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(repository.Object);
        return new ImportServiceImplementation(
            reader.Object,
            matcher.Object,
            repositoryFactory.Object,
            NullLogger<ImportServiceImplementation>.Instance);
    }

    private static Mock<IJsonProductReader> CreateReader(
        IReadOnlyList<IReadOnlyList<ProductEntry>> batches)
    {
        Mock<IJsonProductReader> reader = new();
        reader.SetupGet(instance => instance.ValidationErrors)
            .Returns([]);
        reader.Setup(instance => instance.ReadBatchesAsync(
                It.IsAny<Stream>(),
                BatchSize,
                It.IsAny<CancellationToken>()))
            .Returns(GetBatchesAsync(batches));
        return reader;
    }

    private static CatalogImportOptions CreateOptions()
    {
        return new CatalogImportOptions
        {
            InputDatabasePath = "input.db",
            ProductEntryJsonPath = JsonPath,
            OutputDatabasePath = "output.db",
            BatchSize = BatchSize,
            MarketplaceName = "Marketplace",
            LogLevel = "Information"
        };
    }

    private static ProductEntry CreateEntry(string id, string sellerName, string name)
    {
        return new ProductEntry
        {
            Id = id,
            SellerName = sellerName,
            Name = name,
            Brand = "Brand",
            Category = "Category"
        };
    }

    private static async IAsyncEnumerable<IReadOnlyList<ProductEntry>> GetBatchesAsync(
        IReadOnlyList<IReadOnlyList<ProductEntry>> batches)
    {
        await Task.Yield();
        foreach (IReadOnlyList<ProductEntry> batch in batches)
        {
            yield return batch;
        }
    }

    private static MemoryStream CreateJsonStream(string json)
    {
        return new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(json),
            writable: false);
    }

    private static async IAsyncEnumerable<Product> GetProductsAsync()
    {
        await Task.Yield();
        yield break;
    }
}
