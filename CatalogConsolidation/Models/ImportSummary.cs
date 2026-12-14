namespace CatalogConsolidation.Models;

/// <summary>
/// Contains aggregate import counts and status.
/// </summary>
public sealed class ImportSummary
{
    /// <summary>Gets or sets the number of created canonical products.</summary>
    public int CreatedProducts { get; set; }

    /// <summary>Gets or sets the number of matched canonical products.</summary>
    public int MatchedProducts { get; set; }

    /// <summary>Gets or sets the number of created seller links.</summary>
    public int LinkedSellers { get; set; }

    /// <summary>Gets or sets the number of skipped duplicate records.</summary>
    public int SkippedDuplicates { get; set; }

    /// <summary>Gets or sets the number of failed records.</summary>
    public int FailedRecords { get; set; }

    /// <summary>Gets or sets the number of successfully processed records.</summary>
    public int ProcessedRecords { get; set; }

    /// <summary>Gets or sets the number of completed import batches.</summary>
    public int ProcessedBatches { get; set; }
}
