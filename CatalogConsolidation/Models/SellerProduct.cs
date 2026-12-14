namespace CatalogConsolidation.Models;

/// <summary>
/// Represents a link between a seller external product and a canonical product.
/// </summary>
public sealed class SellerProduct
{
    /// <summary>Gets or sets the link identifier.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the seller name.</summary>
    public string SellerName { get; set; } = string.Empty;

    /// <summary>Gets or sets the canonical product identifier.</summary>
    public int ProductId { get; set; }

    /// <summary>Gets or sets the seller external product identifier.</summary>
    public string SellerProductId { get; set; } = string.Empty;
}
