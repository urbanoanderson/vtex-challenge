using CatalogConsolidation.Data;
using Microsoft.Data.Sqlite;

namespace CatalogConsolidation.Tests.Data;

/// <summary>
/// Tests SQLite database copying and schema migration behavior.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CatalogDbMigrationTests
{
    private string _testDirectory = string.Empty;

    /// <summary>
    /// Creates an isolated database directory.
    /// </summary>
    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            $"CatalogConsolidation-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDirectory);
    }

    /// <summary>
    /// Removes the isolated database directory.
    /// </summary>
    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_testDirectory))
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    /// <summary>
    /// Verifies the original schema is migrated once and existing links survive.
    /// </summary>
    [TestMethod]
    [Description("An original SellerProduct table should become TEXT and retain existing links.")]
    public void Migrate_OriginalSchema_PreservesLinksAndUsesText()
    {
        string databasePath = CreateDatabasePath("original.db");
        CreateOriginalSchema(databasePath);

        CatalogDbContext context = new(databasePath);
        CatalogDbMigration migration = new(context);
        migration.Migrate();

        AssertSellerProductIdType(databasePath, "TEXT");
        Assert.AreEqual(123, ReadExternalId(databasePath));
        Assert.AreEqual(1, CountRows(databasePath, "SellerProduct"));
    }

    /// <summary>
    /// Verifies repeated migration does not duplicate data or indexes.
    /// </summary>
    [TestMethod]
    [Description("Migrating the current schema repeatedly should be safe.")]
    public void Migrate_MigratedSchemaTwice_PreservesOneLink()
    {
        string databasePath = CreateDatabasePath("rerun.db");
        CreateOriginalSchema(databasePath);
        CatalogDbContext context = new(databasePath);
        CatalogDbMigration migration = new(context);

        migration.Migrate();
        migration.Migrate();

        Assert.AreEqual(1, CountRows(databasePath, "SellerProduct"));
        Assert.AreEqual(2, CountUniqueIndexes(databasePath));
    }

    /// <summary>
    /// Verifies separate input and output paths preserve the input database.
    /// </summary>
    [TestMethod]
    [Description("A separate output database should be copied without changing the input.")]
    public void PrepareOutputDatabase_SeparatePaths_PreservesInput()
    {
        string inputPath = CreateDatabasePath("input.db");
        string outputPath = CreateDatabasePath("output.db");
        CreateOriginalSchema(inputPath);
        byte[] inputBefore = File.ReadAllBytes(inputPath);

        CatalogDbContext context = new(outputPath);
        CatalogDbMigration migration = new(context);
        bool copied = migration.PrepareOutputDatabase(inputPath, outputPath);
        migration.Migrate();

        Assert.IsTrue(copied);
        CollectionAssert.AreEqual(inputBefore, ReadInputBeforeMigration(inputPath));
        AssertSellerProductIdType(outputPath, "TEXT");
    }

    /// <summary>
    /// Verifies identical paths modify the file in place.
    /// </summary>
    [TestMethod]
    [Description("Identical input and output paths should migrate the existing file.")]
    public void PrepareOutputDatabase_IdenticalPaths_DoesNotCopy()
    {
        string databasePath = CreateDatabasePath("in-place.db");
        CreateOriginalSchema(databasePath);
        CatalogDbContext context = new(databasePath);
        CatalogDbMigration migration = new(context);

        bool copied = migration.PrepareOutputDatabase(databasePath, databasePath);
        migration.Migrate();

        Assert.IsFalse(copied);
        AssertSellerProductIdType(databasePath, "TEXT");
    }

    private string CreateDatabasePath(string fileName)
    {
        return Path.Combine(_testDirectory, fileName);
    }

    private static byte[] ReadInputBeforeMigration(string inputPath)
    {
        return File.ReadAllBytes(inputPath);
    }

    private static void CreateOriginalSchema(string databasePath)
    {
        CatalogDbContext context = new(databasePath);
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

            INSERT INTO Product (Id, Name, Brand, Category)
            VALUES (1, 'Test Product', 'Test Brand', 'Test Category');

            INSERT INTO SellerProduct
                (Id, SellerName, ProductId, SellerProductId)
            VALUES (1, 'Seller One', 1, 123);
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private static void AssertSellerProductIdType(string databasePath, string expectedType)
    {
        CatalogDbContext context = new(databasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA table_info(SellerProduct);";
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), "SellerProductId", StringComparison.OrdinalIgnoreCase))
            {
                Assert.AreEqual(expectedType, reader.GetString(2));
                return;
            }
        }

        Assert.Fail("SellerProductId column was not found.");
    }

    private static int ReadExternalId(string databasePath)
    {
        CatalogDbContext context = new(databasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT CAST(SellerProductId AS INTEGER) FROM SellerProduct WHERE Id = 1;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int CountRows(string databasePath, string tableName)
    {
        CatalogDbContext context = new(databasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int CountUniqueIndexes(string databasePath)
    {
        CatalogDbContext context = new(databasePath);
        using SqliteConnection connection = context.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'index'
              AND name LIKE 'UX_SellerProduct_%';
            """;
        return Convert.ToInt32(command.ExecuteScalar());
    }
}
