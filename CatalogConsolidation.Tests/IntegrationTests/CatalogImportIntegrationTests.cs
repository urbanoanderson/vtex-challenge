using CatalogConsolidation.Models;
using CatalogConsolidation.Data;
using Microsoft.Data.Sqlite;

namespace CatalogConsolidation.Tests.IntegrationTests;

/// <summary>
/// Tests complete catalog import flows with real components and isolated databases.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CatalogImportIntegrationTests
{
    private const string ExistingProductName = "Headphones Sony WH-1000XM5";
    private const string ExistingBrand = "Sony";
    private const string ExistingExternalId = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d";
    private const string NewExternalId = "b2c3d4e5-f6a7-4b5c-9d0e-1f2a3b4c5d6e";

    /// <summary>
    /// Verifies an existing product receives a seller link without duplication.
    /// </summary>
    [TestMethod]
    [Description("A matching seller entry should retain one product and add seller and marketplace links.")]
    public async Task ImportAsync_ExistingProductAndDifferentSeller_MatchesOneProduct()
    {
        using CatalogImportTestFixture fixture = new();
        fixture.SeedProduct(1, ExistingProductName, ExistingBrand, "Electronics");
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller One",
                "Name":"  HEADPHONES SONY WH-1000XM5  ",
                "Brand":"SONY",
                "Category":"Audio"
              }
            ]
            """);

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(1, fixture.CountRows("Product"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Marketplace"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Seller One"));
        Assert.IsTrue(fixture.SellerLinkExists("Seller One", NewExternalId));
        Assert.AreEqual(1, summary.ProcessedRecords);
        Assert.AreEqual(1, summary.MatchedProducts);
        Assert.AreEqual(1, summary.LinkedSellers);
        Assert.AreEqual(0, summary.CreatedProducts);
    }

    /// <summary>
    /// Verifies an unrelated seller entry creates a new canonical product.
    /// </summary>
    [TestMethod]
    [Description("An unrelated valid entry should create one product and one seller link.")]
    public async Task ImportAsync_UnrelatedEntry_CreatesNewProduct()
    {
        using CatalogImportTestFixture fixture = new();
        fixture.SeedProduct(1, ExistingProductName, ExistingBrand, "Electronics");
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller Two",
                "Name":"Camera Canon EOS R6",
                "Brand":"Canon",
                "Category":"Photography"
              }
            ]
            """);

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(2, fixture.CountRows("Product"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Marketplace"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Seller Two"));
        Assert.AreEqual(1, summary.CreatedProducts);
        Assert.AreEqual(1, summary.LinkedSellers);
    }

    /// <summary>
    /// Verifies normalized duplicate products create only one canonical product.
    /// </summary>
    [TestMethod]
    [Description("Minor normalized name variants in one batch should share one canonical product.")]
    public async Task ImportAsync_NormalizedDuplicatesInBatch_CreatesOneProduct()
    {
        using CatalogImportTestFixture fixture = new();
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{ExistingExternalId}}",
                "SellerName":"Seller One",
                "Name":"Headphones Sony WH-1000XM5",
                "Brand":"Sony",
                "Category":"Electronics"
              },
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller Two",
                "Name":"  HEADPHONES  SONY WH-1000XM5 ",
                "Brand":"Sony",
                "Category":"Audio"
              }
            ]
            """);

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(1, fixture.CountRows("Product"));
        Assert.AreEqual(2, fixture.CountRows("SellerProduct") - fixture.CountSellerLinks("Marketplace"));
        Assert.IsTrue(fixture.SellerLinkExists("Seller One", ExistingExternalId));
        Assert.IsTrue(fixture.SellerLinkExists("Seller Two", NewExternalId));
        Assert.AreEqual(1, summary.CreatedProducts);
        Assert.AreEqual(1, summary.MatchedProducts);
        Assert.AreEqual(2, summary.LinkedSellers);
    }

    /// <summary>
    /// Verifies malformed entries are skipped while later valid entries continue.
    /// </summary>
    [TestMethod]
    [Description("One malformed GUID should be skipped without stopping later valid entries.")]
    public async Task ImportAsync_MalformedEntryBetweenValidEntries_SkipsAndContinues()
    {
        using CatalogImportTestFixture fixture = new();
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{ExistingExternalId}}",
                "SellerName":"Seller One",
                "Name":"Camera Canon EOS R6",
                "Brand":"Canon",
                "Category":"Photography"
              },
              {
                "Id":"not-a-guid",
                "SellerName":"Seller Bad",
                "Name":"Invalid Product",
                "Brand":"Bad Brand",
                "Category":"Invalid"
              },
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller Two",
                "Name":"Portable Charger Anker 20000mAh",
                "Brand":"Anker",
                "Category":"Accessories"
              }
            ]
            """);

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(2, summary.CreatedProducts);
        Assert.AreEqual(2, summary.LinkedSellers);
        Assert.AreEqual(1, summary.FailedRecords);
        Assert.IsTrue(fixture.SellerLinkExists("Seller One", ExistingExternalId));
        Assert.IsTrue(fixture.SellerLinkExists("Seller Two", NewExternalId));
        Assert.IsFalse(fixture.SellerLinkExists("Seller Bad", "not-a-guid"));
    }

    /// <summary>
    /// Verifies rerunning the import does not duplicate products or links.
    /// </summary>
    [TestMethod]
    [Description("A second run should retain stable products and seller links.")]
    public async Task ImportAsync_Rerun_IsIdempotent()
    {
        using CatalogImportTestFixture fixture = new();
        await using MemoryStream firstJson = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller One",
                "Name":"Camera Canon EOS R6",
                "Brand":"Canon",
                "Category":"Photography"
              }
            ]
            """);

        ImportSummary firstSummary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            firstJson);

        await using MemoryStream secondJson = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller One",
                "Name":"Camera Canon EOS R6",
                "Brand":"Canon",
                "Category":"Photography"
              }
            ]
            """);

        ImportSummary secondSummary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            secondJson);

        Assert.AreEqual(1, firstSummary.CreatedProducts);
        Assert.AreEqual(1, firstSummary.LinkedSellers);
        Assert.AreEqual(1, fixture.CountRows("Product"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Seller One"));
        Assert.AreEqual(0, secondSummary.CreatedProducts);
        Assert.AreEqual(0, secondSummary.LinkedSellers);
        Assert.AreEqual(1, secondSummary.SkippedDuplicates);
    }

    /// <summary>
    /// Verifies empty JSON creates no catalog records.
    /// </summary>
    [TestMethod]
    [Description("An empty JSON array should produce a zero summary and no seller links.")]
    public async Task ImportAsync_EmptyJsonArray_ReturnsZeroSummary()
    {
        using CatalogImportTestFixture fixture = new();
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream("[]");

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(0, summary.ProcessedRecords);
        Assert.AreEqual(0, summary.ProcessedBatches);
        Assert.AreEqual(0, fixture.CountRows("Product"));
        Assert.AreEqual(0, fixture.CountRows("SellerProduct"));
    }

    /// <summary>
    /// Verifies marketplace consolidation can be disabled.
    /// </summary>
    [TestMethod]
    [Description("When consolidation is disabled, existing products should not get marketplace links.")]
    public async Task ImportAsync_MarketplaceConsolidationDisabled_AddsNoMarketplaceLinks()
    {
        using CatalogImportTestFixture fixture = new();
        fixture.SeedProduct(1, ExistingProductName, ExistingBrand, "Electronics");
        fixture.Options.ConsolidateMarketplaceProducts = false;
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{NewExternalId}}",
                "SellerName":"Seller One",
                "Name":"  HEADPHONES SONY WH-1000XM5  ",
                "Brand":"SONY",
                "Category":"Audio"
              }
            ]
            """);

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(1, fixture.CountRows("Product"));
        Assert.AreEqual(0, fixture.CountSellerLinks("Marketplace"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Seller One"));
        Assert.AreEqual(1, summary.MatchedProducts);
        Assert.AreEqual(1, summary.LinkedSellers);
    }

    /// <summary>
    /// Verifies repeated seller links are skipped within a batch.
    /// </summary>
    [TestMethod]
    [Description("The same seller and external ID repeated twice should create one product and one link.")]
    public async Task ImportAsync_RepeatedSellerLinkInBatch_SkipsDuplicateLink()
    {
        using CatalogImportTestFixture fixture = new();
        await using MemoryStream json = CatalogImportTestFixture.CreateJsonStream(
            $$"""
            [
              {
                "Id":"{{ExistingExternalId}}",
                "SellerName":"Seller One",
                "Name":"Headphones Sony WH-1000XM5",
                "Brand":"Sony",
                "Category":"Electronics"
              },
              {
                "Id":"{{ExistingExternalId}}",
                "SellerName":"Seller One",
                "Name":"Headphones Sony WH-1000XM5",
                "Brand":"Sony",
                "Category":"Electronics"
              }
            ]
            """);

        ImportSummary summary = await fixture.ImportService.ImportAsync(
            fixture.Options,
            json);

        Assert.AreEqual(1, fixture.CountRows("Product"));
        Assert.AreEqual(1, fixture.CountSellerLinks("Seller One"));
        Assert.AreEqual(1, summary.CreatedProducts);
        Assert.AreEqual(1, summary.LinkedSellers);
        Assert.AreEqual(1, summary.SkippedDuplicates);
    }

    /// <summary>
    /// Verifies foreign-key enforcement rejects a missing product.
    /// </summary>
    [TestMethod]
    [Description("A seller link with a missing product ID should raise a SQLite foreign-key exception.")]
    public async Task InsertSellerProduct_MissingProduct_RejectsForeignKey()
    {
        using CatalogImportTestFixture fixture = new();
        ICatalogRepository repository = await fixture.PrepareRepositoryAsync();
        SellerProduct link = new()
        {
            SellerName = "Seller Invalid",
            ProductId = 999,
            SellerProductId = ExistingExternalId
        };

        await Assert.ThrowsExactlyAsync<SqliteException>(async () =>
        {
            await Task.Yield();
            repository.InsertSellerProduct(link);
        });

        Assert.AreEqual(0, fixture.CountSellerLinks("Seller Invalid"));
    }
}
