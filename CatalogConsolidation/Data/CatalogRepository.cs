using System.Security.Cryptography;
using System.Text;
using CatalogConsolidation.Models;
using Microsoft.Data.Sqlite;

namespace CatalogConsolidation.Data;

/// <summary>
/// Performs parameterized catalog database operations.
/// </summary>
public sealed class CatalogRepository : ICatalogRepository
{
    private readonly CatalogDbContext _context;

    /// <summary>
    /// Creates a catalog repository.
    /// </summary>
    /// <param name="context">SQLite database context.</param>
    public CatalogRepository(CatalogDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<Product> GetProductsAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await using SqliteConnection connection = _context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, Name, Brand, Category
            FROM Product
            ORDER BY Id;
            """;

        using SqliteDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            yield return new Product
            {
                Id = reader.GetInt32(0),
                Name = reader.GetString(1),
                Brand = reader.IsDBNull(2) ? null : reader.GetString(2),
                Category = reader.IsDBNull(3) ? null : reader.GetString(3)
            };
        }
    }

    /// <inheritdoc />
    public bool InsertSellerProduct(SellerProduct sellerProduct)
    {
        ArgumentNullException.ThrowIfNull(sellerProduct);
        ArgumentException.ThrowIfNullOrWhiteSpace(sellerProduct.SellerName);
        ArgumentException.ThrowIfNullOrWhiteSpace(sellerProduct.SellerProductId);

        using SqliteConnection connection = _context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT OR IGNORE INTO SellerProduct
                (SellerName, ProductId, SellerProductId)
            VALUES
                ($sellerName, $productId, $sellerProductId);
            """;
        command.Parameters.AddWithValue("$sellerName", sellerProduct.SellerName);
        command.Parameters.AddWithValue("$productId", sellerProduct.ProductId);
        command.Parameters.AddWithValue("$sellerProductId", sellerProduct.SellerProductId);
        return command.ExecuteNonQuery() == 1;
    }

    /// <inheritdoc />
    public async Task<int> RegisterMarketplaceProductsAsync(
        string marketplaceName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(marketplaceName);

        int inserted = 0;
        await foreach (Product product in GetProductsAsync(cancellationToken).ConfigureAwait(false))
        {
            SellerProduct link = new()
            {
                SellerName = marketplaceName,
                ProductId = product.Id,
                SellerProductId = CreateStableExternalId(marketplaceName, product.Id)
            };

            if (InsertSellerProduct(link))
            {
                inserted++;
            }
        }

        return inserted;
    }

    /// <inheritdoc />
    public async Task<ImportSummary> ProcessBatchAsync(
        IReadOnlyList<CatalogBatchEntry> entries,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);

        ImportSummary summary = new()
        {
            ProcessedRecords = entries.Count,
            ProcessedBatches = 1
        };

        await using SqliteConnection connection = _context.OpenConnection();
        await using SqliteTransaction transaction =
            connection.BeginTransaction();

        try
        {
            foreach (CatalogBatchEntry batchEntry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ProductEntry entry = batchEntry.Entry;
                ArgumentException.ThrowIfNullOrWhiteSpace(entry.SellerName);
                ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
                ArgumentException.ThrowIfNullOrWhiteSpace(entry.Name);

                int productId;
                if (batchEntry.CreateProduct
                    || batchEntry.MatchedProduct is null
                    || batchEntry.MatchedProduct.Id <= 0)
                {
                    Product product = batchEntry.MatchedProduct ?? new Product
                    {
                        Name = entry.Name,
                        Brand = entry.Brand,
                        Category = entry.Category
                    };

                    product.Name = entry.Name;
                    product.Brand ??= entry.Brand;
                    product.Category ??= entry.Category;

                    using SqliteCommand insertProduct = connection.CreateCommand();
                    insertProduct.Transaction = transaction;
                    insertProduct.CommandText =
                        """
                        INSERT INTO Product (Name, Brand, Category)
                        VALUES ($name, $brand, $category);
                        SELECT last_insert_rowid();
                        """;
                    insertProduct.Parameters.AddWithValue("$name", product.Name);
                    insertProduct.Parameters.AddWithValue("$brand", (object?)product.Brand ?? DBNull.Value);
                    insertProduct.Parameters.AddWithValue("$category", (object?)product.Category ?? DBNull.Value);

                    object? insertedId = await insertProduct.ExecuteScalarAsync(cancellationToken);
                    productId = Convert.ToInt32(insertedId);
                    product.Id = productId;
                    summary.CreatedProducts++;
                }
                else
                {
                    productId = batchEntry.MatchedProduct.Id;
                    summary.MatchedProducts++;
                }

                using SqliteCommand insertLink = connection.CreateCommand();
                insertLink.Transaction = transaction;
                insertLink.CommandText =
                    """
                    INSERT OR IGNORE INTO SellerProduct
                        (SellerName, ProductId, SellerProductId)
                    VALUES ($sellerName, $productId, $sellerProductId);
                    """;
                insertLink.Parameters.AddWithValue("$sellerName", entry.SellerName);
                insertLink.Parameters.AddWithValue("$productId", productId);
                insertLink.Parameters.AddWithValue("$sellerProductId", entry.Id);

                int affected = await insertLink.ExecuteNonQueryAsync(cancellationToken);
                if (affected == 1)
                {
                    summary.LinkedSellers++;
                }
                else
                {
                    summary.SkippedDuplicates++;
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return summary;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static string CreateStableExternalId(string marketplaceName, int productId)
    {
        string value = $"{marketplaceName.Trim()}\0{productId}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        return new Guid(guidBytes).ToString("D");
    }
}
