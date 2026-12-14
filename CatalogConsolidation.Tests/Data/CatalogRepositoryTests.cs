using CatalogConsolidation.Data;
using CatalogConsolidation.Models;
using Microsoft.Data.Sqlite;

namespace CatalogConsolidation.Tests.Data;

/// <summary>
/// Tests catalog repository inserts and rerun behavior.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CatalogRepositoryTests
{
    private string _databasePath = string.Empty;
    private CatalogDbContext _context = null!;

    /// <summary>
    /// Creates an isolated migrated database.
    /// </summary>
    [TestInitialize]
    public void Initialize()
    {
        _databasePath = Path.Combine(
            Path.GetTempPath(),
            $"CatalogRepository-{Guid.NewGuid():N}.db");
        _context = new CatalogDbContext(_databasePath);
        CreateSchema();
    }

    /// <summary>
    /// Deletes the isolated database.
    /// </summary>
    [TestCleanup]
    public void Cleanup()
    {
        if (File.Exists(_databasePath))
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            File.Delete(_databasePath);
        }
    }

    /// <summary>
    /// Verifies seller links are inserted as parameterized rows.
    /// </summary>
    [TestMethod]
    [Description("A valid seller link should be inserted once.")]
    public void InsertSellerProduct_ValidLink_InsertsLink()
    {
        CatalogRepository repository = new(_context);
        SellerProduct link = CreateLink("Seller One", "external-1");

        bool inserted = repository.InsertSellerProduct(link);

        Assert.IsTrue(inserted);
        Assert.AreEqual(1, CountLinks());
    }

    /// <summary>
    /// Verifies duplicate seller links are ignored.
    /// </summary>
    [TestMethod]
    [Description("A repeated seller link should be ignored on rerun.")]
    public void InsertSellerProduct_DuplicateLink_IgnoresDuplicate()
    {
        CatalogRepository repository = new(_context);
        SellerProduct link = CreateLink("Seller One", "external-1");
        repository.InsertSellerProduct(link);

        bool inserted = repository.InsertSellerProduct(link);

        Assert.IsFalse(inserted);
        Assert.AreEqual(1, CountLinks());
    }

    /// <summary>
    /// Verifies foreign-key violations are rejected.
    /// </summary>
    [TestMethod]
    [Description("A link with a missing product should raise a SQLite foreign-key error.")]
    public void InsertSellerProduct_MissingProduct_ThrowsForeignKeyException()
    {
        CatalogRepository repository = new(_context);
        SellerProduct link = CreateLink("Seller One", "external-1");
        link.ProductId = 999;

        Assert.ThrowsExactly<SqliteException>(() =>
            repository.InsertSellerProduct(link));
    }

    /// <summary>
    /// Verifies marketplace registration is stable and rerun-safe.
    /// </summary>
    [TestMethod]
    [Description("Marketplace registration should create one stable link per rerun.")]
    public async Task RegisterMarketplaceProductsAsync_Rerun_ReturnsOneThenZero()
    {
        CatalogRepository repository = new(_context);

        int firstInsertCount = await repository.RegisterMarketplaceProductsAsync("Marketplace");
        int secondInsertCount = await repository.RegisterMarketplaceProductsAsync("Marketplace");

        Assert.AreEqual(1, firstInsertCount);
        Assert.AreEqual(0, secondInsertCount);
        Assert.AreEqual(1, CountMarketplaceLinks());
    }

    /// <summary>
    /// Verifies product reads are streamed incrementally.
    /// </summary>
    [TestMethod]
    [Description("The product query should yield catalog rows as they are read.")]
    public async Task GetProductsAsync_ExistingProduct_YieldsProduct()
    {
        CatalogRepository repository = new(_context);
        List<Product> products = [];

        await foreach (Product product in repository.GetProductsAsync())
        {
            products.Add(product);
        }

        Assert.HasCount(1, products);
        Assert.AreEqual(1, products[0].Id);
        Assert.AreEqual("Test Product", products[0].Name);
    }

    /// <summary>
    /// Verifies registration with no products creates no links.
    /// </summary>
    [TestMethod]
    [Description("An empty catalog should produce a zero registration count.")]
    public async Task RegisterMarketplaceProductsAsync_EmptyCatalog_ReturnsZero()
    {
        using (SqliteConnection connection = _context.OpenConnection())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM Product;";
            command.ExecuteNonQuery();
        }

        CatalogRepository repository = new(_context);

        int inserted = await repository.RegisterMarketplaceProductsAsync("Marketplace");

        Assert.AreEqual(0, inserted);
        Assert.AreEqual(0, CountMarketplaceLinks());
    }

    /// <summary>
    /// Verifies a batch creates products and links in one transaction.
    /// </summary>
    [TestMethod]
    [Description("A batch with a new product should create one product and one seller link.")]
    public async Task ProcessBatchAsync_NewProductAndLink_ReturnsCreatedCounts()
    {
        CatalogRepository repository = new(_context);
        ProductEntry entry = new()
        {
            Id = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d",
            SellerName = "Seller One",
            Name = "New Product",
            Brand = "Brand",
            Category = "Category"
        };
        CatalogBatchEntry batchEntry = new(
            entry,
            matchedProduct: new Product
            {
                Name = entry.Name,
                Brand = entry.Brand,
                Category = entry.Category
            },
            createProduct: true);

        ImportSummary summary = await repository.ProcessBatchAsync([batchEntry]);

        Assert.AreEqual(1, summary.CreatedProducts);
        Assert.AreEqual(1, summary.LinkedSellers);
        Assert.AreEqual(2, CountRows("Product"));
    }

    /// <summary>
    /// Verifies duplicate seller links are skipped within a batch.
    /// </summary>
    [TestMethod]
    [Description("Repeated seller links in one batch should leave only one database row.")]
    public async Task ProcessBatchAsync_RepeatedLink_SkipsDuplicate()
    {
        CatalogRepository repository = new(_context);
        ProductEntry entry = new()
        {
            Id = "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d",
            SellerName = "Seller One",
            Name = "Repeated Product",
            Brand = "Brand",
            Category = "Category"
        };
        CatalogBatchEntry first = new(entry, new Product
        {
            Name = entry.Name,
            Brand = entry.Brand,
            Category = entry.Category
        }, createProduct: true);
        CatalogBatchEntry second = new(entry, first.MatchedProduct, createProduct: false);

        ImportSummary firstSummary = await repository.ProcessBatchAsync([first]);
        ImportSummary secondSummary = await repository.ProcessBatchAsync([second]);

        Assert.AreEqual(1, firstSummary.LinkedSellers);
        Assert.AreEqual(1, secondSummary.SkippedDuplicates);
        Assert.AreEqual(1, CountLinks());
    }

    /// <summary>
    /// Verifies a database batch failure rolls back all batch inserts.
    /// </summary>
    [TestMethod]
    [Description("A late batch failure should leave no products or links from that batch.")]
    public async Task ProcessBatchAsync_LateInvalidEntry_RollsBackBatch()
    {
        CatalogRepository repository = new(_context);
        CatalogBatchEntry first = CreateCreateBatchEntry(
            "a1b2c3d4-e5f6-4a5b-8c9d-0e1f2a3b4c5d",
            "Seller One",
            "First Product");
        CatalogBatchEntry second = CreateCreateBatchEntry(
            "b2c3d4e5-f6a7-4b5c-9d0e-1f2a3b4c5d6e",
            " ",
            "Second Product");

        await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
            repository.ProcessBatchAsync([first, second]));

        Assert.AreEqual(1, CountRows("Product"));
        Assert.AreEqual(0, CountLinks());
    }

    private static CatalogBatchEntry CreateCreateBatchEntry(
        string externalId,
        string sellerName,
        string productName)
    {
        ProductEntry entry = new()
        {
            Id = externalId,
            SellerName = sellerName,
            Name = productName,
            Brand = "Brand",
            Category = "Category"
        };
        Product product = new()
        {
            Name = productName,
            Brand = entry.Brand,
            Category = entry.Category
        };
        return new CatalogBatchEntry(entry, product, createProduct: true);
    }

    private int CountRows(string tableName)
    {
        using SqliteConnection connection = _context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private void CreateSchema()
    {
        using SqliteConnection connection = _context.OpenConnection();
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
            INSERT INTO Product (Id, Name, Brand, Category)
            VALUES (1, 'Test Product', 'Test Brand', 'Test Category');

            CREATE TABLE SellerProduct (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SellerName TEXT NOT NULL,
                ProductId INTEGER NOT NULL,
                SellerProductId TEXT NOT NULL,
                FOREIGN KEY (ProductId) REFERENCES Product (Id)
            );
            CREATE UNIQUE INDEX UX_SellerProduct_SellerName_SellerProductId
                ON SellerProduct (SellerName, SellerProductId);
            CREATE UNIQUE INDEX UX_SellerProduct_SellerName_ProductId
                ON SellerProduct (SellerName, ProductId);
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private static SellerProduct CreateLink(string sellerName, string externalId)
    {
        return new SellerProduct
        {
            SellerName = sellerName,
            ProductId = 1,
            SellerProductId = externalId
        };
    }

    private int CountLinks()
    {
        using SqliteConnection connection = _context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM SellerProduct;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private int CountMarketplaceLinks()
    {
        using SqliteConnection connection = _context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM SellerProduct WHERE SellerName = 'Marketplace';";
        return Convert.ToInt32(command.ExecuteScalar());
    }
}
