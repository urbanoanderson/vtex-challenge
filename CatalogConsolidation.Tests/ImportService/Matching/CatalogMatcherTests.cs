using CatalogConsolidation.ImportService.Matching;
using CatalogConsolidation.Models;

namespace CatalogConsolidation.Tests.ImportService.Matching;

/// <summary>
/// Tests exact canonical-product duplicate matching.
/// </summary>
[TestClass]
public sealed class CatalogMatcherTests
{
    private const string ProductName = "Headphones Sony WH-1000XM5";
    private const string BrandName = "Sony";

    /// <summary>
    /// Verifies normalized names match despite case and punctuation.
    /// </summary>
    [TestMethod]
    [Description("Normalized matching should match case, whitespace, and punctuation variants.")]
    public async Task MatchAsync_NormalizedVariants_ReturnsExistingProduct()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry("  HEADPHONES, Sony  ", "SONY");
        Product existing = CreateProduct(1, "Headphones-Sony", "Sony");

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsFalse(result.WasCreated);
        Assert.AreSame(existing, result.MatchedProduct);
    }

    /// <summary>
    /// Verifies name plus brand matching.
    /// </summary>
    [TestMethod]
    [Description("Different known brands should not match the same name.")]
    public async Task MatchAsync_SameNameDifferentBrand_ReturnsCreateDecision()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry(ProductName, "Different Brand");
        Product existing = CreateProduct(1, ProductName, BrandName);

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsTrue(result.WasCreated);
        Assert.IsNull(result.MatchedProduct);
    }

    /// <summary>
    /// Verifies category is not part of matching.
    /// </summary>
    [TestMethod]
    [Description("Category differences should not prevent an exact name and brand match.")]
    public async Task MatchAsync_CategoryDiffers_ReturnsExistingProduct()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry(ProductName, BrandName);
        entry.Category = "Photography";
        Product existing = CreateProduct(1, ProductName, BrandName);
        existing.Category = "Photo";

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsFalse(result.WasCreated);
        Assert.AreSame(existing, result.MatchedProduct);
    }

    /// <summary>
    /// Verifies missing incoming brand can match a known brand by name.
    /// </summary>
    [TestMethod]
    [Description("A missing incoming brand should allow name matching.")]
    public async Task MatchAsync_NullIncomingBrand_ReturnsNameMatch()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry(ProductName, brand: null);
        Product existing = CreateProduct(1, ProductName, BrandName);

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsFalse(result.WasCreated);
        Assert.AreSame(existing, result.MatchedProduct);
    }

    /// <summary>
    /// Verifies unrelated names do not match.
    /// </summary>
    [TestMethod]
    [Description("Unrelated names should produce a create decision.")]
    public async Task MatchAsync_UnrelatedName_ReturnsCreateDecision()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry("Camera Canon EOS R6", "Canon");
        Product existing = CreateProduct(1, ProductName, BrandName);

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsTrue(result.WasCreated);
    }

    /// <summary>
    /// Verifies matching disabled uses direct semantics.
    /// </summary>
    [TestMethod]
    [Description("With normalization disabled, punctuation variants should not match.")]
    public async Task MatchAsync_NormalizationDisabled_ReturnsCreateDecision()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: false);
        ProductEntry entry = CreateEntry("Headphones-Sony", BrandName);
        Product existing = CreateProduct(1, "Headphones Sony", BrandName);

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsTrue(result.WasCreated);
    }

    /// <summary>
    /// Verifies direct normalized disabled matching is case-sensitive by name.
    /// </summary>
    [TestMethod]
    [Description("With normalization disabled, different name casing should not match.")]
    public async Task MatchAsync_NormalizationDisabledMixedCase_ReturnsCreateDecision()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: false);
        ProductEntry entry = CreateEntry("headphones sony", BrandName);
        Product existing = CreateProduct(1, "Headphones Sony", BrandName);

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsTrue(result.WasCreated);
    }

    /// <summary>
    /// Verifies a repeated entry is stable across matching calls.
    /// </summary>
    [TestMethod]
    [Description("The same seller external Id should resolve to the same canonical product.")]
    public async Task MatchAsync_RepeatedExternalIdAndEntry_ReturnsSameProduct()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry(ProductName, BrandName);
        entry.Id = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d";
        Product existing = CreateProduct(1, ProductName, BrandName);

        CatalogMatchResult first = await matcher.MatchAsync(entry, CreateProducts(existing));
        CatalogMatchResult second = await matcher.MatchAsync(entry, CreateProducts(existing));

        Assert.AreSame(first.MatchedProduct, second.MatchedProduct);
    }

    /// <summary>
    /// Verifies Unicode variants match.
    /// </summary>
    [TestMethod]
    [Description("Accented and unaccented names should match when normalization is enabled.")]
    public async Task MatchAsync_AccentedNames_ReturnsExistingProduct()
    {
        CatalogMatcher matcher = new(new ProductNameNormalizer(), normalizeProductNames: true);
        ProductEntry entry = CreateEntry("Câmera Élite", "Canon");
        Product existing = CreateProduct(1, "Camera Elite", "Canon");

        CatalogMatchResult result = await matcher.MatchAsync(
            entry,
            CreateProducts(existing));

        Assert.IsFalse(result.WasCreated);
        Assert.AreSame(existing, result.MatchedProduct);
    }

    private static ProductEntry CreateEntry(string name, string? brand)
    {
        return new ProductEntry
        {
            Id = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d",
            SellerName = "Seller",
            Name = name,
            Brand = brand,
            Category = "Category"
        };
    }

    private static Product CreateProduct(int id, string name, string? brand)
    {
        return new Product
        {
            Id = id,
            Name = name,
            Brand = brand,
            Category = "Category"
        };
    }

    private static async IAsyncEnumerable<Product> CreateProducts(params Product[] products)
    {
        await Task.Yield();
        foreach (Product product in products)
        {
            yield return product;
        }
    }
}
