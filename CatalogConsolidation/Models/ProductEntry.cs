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
}
