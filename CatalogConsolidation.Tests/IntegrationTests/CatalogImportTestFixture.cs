using CatalogConsolidation.Configuration;
using CatalogConsolidation.Data;
using CatalogConsolidation.ImportService;
using CatalogConsolidation.ImportService.Input;
using CatalogConsolidation.ImportService.Matching;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ImportServiceImplementation = CatalogConsolidation.ImportService.ImportService;

namespace CatalogConsolidation.Tests.IntegrationTests;

/// <summary>
/// Creates isolated SQLite databases and real application components.
/// </summary>
public sealed class CatalogImportTestFixture : IDisposable
{
    private readonly string _testDirectory;
    private readonly ServiceProvider _serviceProvider;
    private bool _disposed;

    /// <summary>
    /// Creates a fixture with a fresh input and output database.
    /// </summary>
    public CatalogImportTestFixture()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            $"CatalogImportIntegration-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDirectory);

        InputDatabasePath = Path.Combine(_testDirectory, "input.db");
        OutputDatabasePath = Path.Combine(_testDirectory, "output.db");
        CreateOriginalDatabase();

        Options = new CatalogImportOptions
        {
            InputDatabasePath = InputDatabasePath,
            ProductEntryJsonPath = "unused-in-integration-test.json",
            OutputDatabasePath = OutputDatabasePath,
            BatchSize = 1000,
            NormalizeProductNames = true,
            ConsolidateMarketplaceProducts = true,
            MarketplaceName = "Marketplace",
            LogLevel = "Information"
        };

        ServiceCollection services = new();
        services.AddSingleton(Options);
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Debug));
        services.AddSingleton<IJsonProductReader, JsonProductReader>();
        services.AddSingleton<ProductNameNormalizer>();
        services.AddSingleton<ICatalogMatcher>(serviceProvider =>
            new CatalogMatcher(
                serviceProvider.GetRequiredService<ProductNameNormalizer>(),
                normalizeProductNames: true));
        services.AddSingleton<ICatalogRepositoryFactory, CatalogRepositoryFactory>();
        services.AddSingleton<IImportService, ImportServiceImplementation>();
        _serviceProvider = services.BuildServiceProvider();

        ImportService = _serviceProvider.GetRequiredService<IImportService>();
    }

    /// <summary>Gets the input database path.</summary>
    public string InputDatabasePath { get; }

    /// <summary>Gets the output database path.</summary>
    public string OutputDatabasePath { get; }

    /// <summary>Gets the configured integration options.</summary>
    public CatalogImportOptions Options { get; }

    /// <summary>Gets the real import service.</summary>
    public IImportService ImportService { get; }

    /// <summary>
    /// Prepares and returns the real output catalog repository.
    /// </summary>
    /// <returns>A migrated catalog repository.</returns>
    public async Task<ICatalogRepository> PrepareRepositoryAsync()
    {
        ICatalogRepositoryFactory factory =
            _serviceProvider.GetRequiredService<ICatalogRepositoryFactory>();
        return await factory.CreateAsync(Options);
    }

    /// <summary>
    /// Creates a UTF-8 JSON array stream.
    /// </summary>
    /// <param name="json">JSON array text.</param>
    /// <returns>A writable JSON stream.</returns>
    public static MemoryStream CreateJsonStream(string json)
    {
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
        return new MemoryStream(bytes, writable: false);
    }

    /// <summary>
    /// Inserts or updates one canonical product in the input database.
    /// </summary>
    /// <param name="id">Internal product ID.</param>
    /// <param name="name">Product name.</param>
    /// <param name="brand">Optional brand.</param>
    /// <param name="category">Optional category.</param>
    public void SeedProduct(int id, string name, string? brand, string? category)
    {
        CatalogDbContext context = new(InputDatabasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO Product (Id, Name, Brand, Category)
            VALUES ($id, $name, $brand, $category)
            ON CONFLICT(Id) DO UPDATE SET
                Name = excluded.Name,
                Brand = excluded.Brand,
                Category = excluded.Category;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$brand", (object?)brand ?? DBNull.Value);
        command.Parameters.AddWithValue("$category", (object?)category ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Counts rows in a table.
    /// </summary>
    /// <param name="tableName">Known table name.</param>
    /// <returns>Row count.</returns>
    public int CountRows(string tableName)
    {
        CatalogDbContext context = new(OutputDatabasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    /// <summary>
    /// Counts seller links matching a seller name.
    /// </summary>
    /// <param name="sellerName">Seller name.</param>
    /// <returns>Link count.</returns>
    public int CountSellerLinks(string sellerName)
    {
        CatalogDbContext context = new(OutputDatabasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM SellerProduct WHERE SellerName = $sellerName;";
        command.Parameters.AddWithValue("$sellerName", sellerName);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    /// <summary>
    /// Returns whether a unique seller link exists.
    /// </summary>
    /// <param name="sellerName">Seller name.</param>
    /// <param name="externalId">External seller product ID.</param>
    /// <returns><see langword="true"/> if the link exists.</returns>
    public bool SellerLinkExists(string sellerName, string externalId)
    {
        CatalogDbContext context = new(OutputDatabasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT COUNT(*)
            FROM SellerProduct
            WHERE SellerName = $sellerName
              AND SellerProductId = $externalId;
            """;
        command.Parameters.AddWithValue("$sellerName", sellerName);
        command.Parameters.AddWithValue("$externalId", externalId);
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        _serviceProvider.Dispose();
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }

        _disposed = true;
    }

    private void CreateOriginalDatabase()
    {
        CatalogDbContext context = new(InputDatabasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            CREATE TABLE Product (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL,
                Brand TEXT,
                Category TEXT
            );

            CREATE TABLE SellerProduct (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SellerName TEXT NOT NULL,
                ProductId INTEGER NOT NULL,
                SellerProductId INTEGER NOT NULL,
                FOREIGN KEY (ProductId) REFERENCES Product (Id)
            );
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
