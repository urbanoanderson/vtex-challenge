namespace CatalogConsolidation.Models;

/// <summary>
/// Represents one seller-specific product input record.
/// </summary>
public sealed class ProductEntry
{
    /// <summary>Gets or sets the seller external product identifier.</summary>
    public string? Id { get; set; }

    /// <summary>Gets or sets the seller name.</summary>
    public string? SellerName { get; set; }

    /// <summary>Gets or sets the product name.</summary>
    public string? Name { get; set; }

    /// <summary>Gets or sets the optional brand.</summary>
    public string? Brand { get; set; }

    /// <summary>Gets or sets the optional category.</summary>
    public string? Category { get; set; }

    /// <summary>
    /// Validates required fields and the external product identifier.
    /// </summary>
    /// <param name="recordNumber">One-based input record number.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for an invalid record number.</exception>
    /// <exception cref="ProductEntryValidationException">Thrown for a missing or malformed field.</exception>
    public void Validate(int recordNumber)
    {
        if (recordNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(recordNumber), "Record number must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new ProductEntryValidationException(recordNumber, "Id", "The Id field is required.");
        }

        if (!Guid.TryParse(Id, out Guid parsedId) || parsedId == Guid.Empty)
        {
            throw new ProductEntryValidationException(recordNumber, "Id", "The Id field must be a valid non-empty GUID.");
        }

        if (string.IsNullOrWhiteSpace(SellerName))
        {
            throw new ProductEntryValidationException(recordNumber, "SellerName", "The SellerName field is required.");
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new ProductEntryValidationException(recordNumber, "Name", "The Name field is required.");
        }

        Id = parsedId.ToString("D");
        SellerName = SellerName.Trim();
        Name = Name.Trim();
        Brand = string.IsNullOrWhiteSpace(Brand) ? null : Brand.Trim();
        Category = string.IsNullOrWhiteSpace(Category) ? null : Category.Trim();
    }
}

/// <summary>
/// Represents a validation failure for one product entry.
/// </summary>
public sealed class ProductEntryValidationException : Exception
{
    /// <summary>
    /// Creates a product-entry validation exception.
    /// </summary>
    /// <param name="recordNumber">One-based input record number.</param>
    /// <param name="fieldName">The field that failed validation.</param>
    /// <param name="message">A concise validation message.</param>
    public ProductEntryValidationException(int recordNumber, string fieldName, string message)
        : base($"Record {recordNumber}: {fieldName}: {message}")
    {
        RecordNumber = recordNumber;
        FieldName = fieldName;
    }

    /// <summary>
    /// Gets the one-based input record number.
    /// </summary>
    public int RecordNumber { get; }

    /// <summary>
    /// Gets the field name that failed validation.
    /// </summary>
    public string FieldName { get; }
}
