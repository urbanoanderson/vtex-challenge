using CatalogConsolidation.Models;

namespace CatalogConsolidation.Tests.Models;

/// <summary>
/// Tests product entry validation and normalization.
/// </summary>
[TestClass]
public sealed class ProductEntryTests
{
    private const string ValidId = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d";
    private const int ValidRecordNumber = 1;

    /// <summary>
    /// Verifies valid values are trimmed and normalized.
    /// </summary>
    [TestMethod]
    [Description("A valid entry should normalize GUID and trim text values.")]
    public void Validate_ValidEntry_NormalizesValues()
    {
        ProductEntry entry = new()
        {
            Id = $" {ValidId} ",
            SellerName = " Seller ",
            Name = " Product ",
            Brand = " Brand ",
            Category = " Category "
        };

        entry.Validate(ValidRecordNumber);

        Assert.AreEqual(ValidId, entry.Id);
        Assert.AreEqual("Seller", entry.SellerName);
        Assert.AreEqual("Product", entry.Name);
        Assert.AreEqual("Brand", entry.Brand);
        Assert.AreEqual("Category", entry.Category);
    }

    /// <summary>
    /// Verifies whitespace optional values become null.
    /// </summary>
    [TestMethod]
    [Description("Blank optional text values should become null.")]
    public void Validate_WhitespaceOptionalValues_ReturnsNull()
    {
        ProductEntry entry = new()
        {
            Id = ValidId,
            SellerName = "Seller",
            Name = "Product",
            Brand = " ",
            Category = "\t"
        };

        entry.Validate(ValidRecordNumber);

        Assert.IsNull(entry.Brand);
        Assert.IsNull(entry.Category);
    }

    /// <summary>
    /// Verifies invalid record numbers are rejected.
    /// </summary>
    [DataRow(0)]
    [DataRow(-1)]
    [TestMethod]
    [Description("A non-positive record number should be rejected.")]
    public void Validate_NonPositiveRecordNumber_ThrowsArgumentOutOfRangeException(
        int recordNumber)
    {
        ProductEntry entry = new()
        {
            Id = ValidId,
            SellerName = "Seller",
            Name = "Product"
        };

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
            entry.Validate(recordNumber));
    }

    /// <summary>
    /// Verifies malformed required values identify the field.
    /// </summary>
    [DataRow(null, "Seller", "Product", "Id")]
    [DataRow("not-a-guid", "Seller", "Product", "Id")]
    [DataRow(ValidId, " ", "Product", "SellerName")]
    [DataRow(ValidId, "Seller", " ", "Name")]
    [TestMethod]
    [Description("Malformed required values should identify the exact field.")]
    public void Validate_InvalidRequiredField_ThrowsFieldValidationException(
        string? id,
        string sellerName,
        string name,
        string expectedField)
    {
        ProductEntry entry = new()
        {
            Id = id,
            SellerName = sellerName,
            Name = name
        };

        ProductEntryValidationException exception =
            Assert.ThrowsExactly<ProductEntryValidationException>(() =>
                entry.Validate(ValidRecordNumber));

        Assert.AreEqual(expectedField, exception.FieldName);
    }
}
