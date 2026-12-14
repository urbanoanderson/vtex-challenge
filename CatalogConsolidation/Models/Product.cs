namespace CatalogConsolidation.Models;

/// <summary>
/// Represents a canonical marketplace product.
/// </summary>
public sealed class Product
{
    /// <summary>Gets or sets the internal product identifier.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the canonical product name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional brand.</summary>
    public string? Brand { get; set; }

    /// <summary>Gets or sets the optional category.</summary>
    public string? Category { get; set; }
}
