using CatalogConsolidation.ImportService.Matching;

namespace CatalogConsolidation.Tests.ImportService.Matching;

/// <summary>
/// Tests Unicode and punctuation product-name normalization.
/// </summary>
[TestClass]
public sealed class ProductNameNormalizerTests
{
    private readonly ProductNameNormalizer _normalizer = new();

    /// <summary>
    /// Verifies case and whitespace normalization.
    /// </summary>
    [TestMethod]
    [Description("Mixed case and extra whitespace should produce a compact normalized key.")]
    public void Normalize_MixedCaseAndWhitespace_ReturnsLowercaseSingleSpaces()
    {
        string result = _normalizer.Normalize("  Test   Product  ");

        Assert.AreEqual("test product", result);
    }

    /// <summary>
    /// Verifies Unicode accents and diacritics are removed.
    /// </summary>
    [TestMethod]
    [Description("Accented Unicode text should compare like its unaccented form.")]
    public void Normalize_UnicodeAccents_ReturnsDecomposedAsciiLetters()
    {
        string result = _normalizer.Normalize("Câmera Élite");

        Assert.AreEqual("camera elite", result);
    }

    /// <summary>
    /// Verifies punctuation and quote differences are insignificant.
    /// </summary>
    [TestMethod]
    [Description("Punctuation and quotes should not split a normalized product key.")]
    public void Normalize_PunctuationAndQuotes_RemovesInsignificantCharacters()
    {
        string result = _normalizer.Normalize("\"Headphones\"—Sony!");

        Assert.AreEqual("headphones sony", result);
    }

    /// <summary>
    /// Verifies blank values normalize to empty.
    /// </summary>
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [TestMethod]
    [Description("Null or blank values should normalize to an empty key.")]
    public void Normalize_BlankValue_ReturnsEmptyString(string? value)
    {
        string result = _normalizer.Normalize(value);

        Assert.AreEqual(string.Empty, result);
    }
}
