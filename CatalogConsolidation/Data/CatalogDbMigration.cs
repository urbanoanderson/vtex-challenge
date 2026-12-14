using Microsoft.Data.Sqlite;

namespace CatalogConsolidation.Data;

/// <summary>
/// Copies and migrates catalog SQLite databases safely.
/// </summary>
public sealed class CatalogDbMigration
{
    private readonly CatalogDbContext _context;

    /// <summary>
    /// Creates a migration service for an output database.
    /// </summary>
    /// <param name="context">SQLite database context.</param>
    public CatalogDbMigration(CatalogDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <summary>
    /// Copies the input database to a separate output database.
    /// </summary>
    /// <param name="inputDatabasePath">Source database path.</param>
    /// <param name="outputDatabasePath">Destination database path.</param>
    /// <returns><see langword="true"/> when the database was copied.</returns>
    public bool PrepareOutputDatabase(string inputDatabasePath, string outputDatabasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputDatabasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDatabasePath);

        string inputFullPath = Path.GetFullPath(inputDatabasePath);
        string outputFullPath = Path.GetFullPath(outputDatabasePath);

        if (!File.Exists(inputFullPath))
        {
            throw new FileNotFoundException("Input database file was not found.", inputFullPath);
        }

        if (StringComparer.OrdinalIgnoreCase.Equals(inputFullPath, outputFullPath))
        {
            return false;
        }

        string? outputDirectory = Path.GetDirectoryName(outputFullPath);
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        if (File.Exists(outputFullPath))
        {
            return false;
        }

        File.Copy(inputFullPath, outputFullPath, overwrite: false);
        return true;
    }

    /// <summary>
    /// Detects and applies the current SellerProduct schema.
    /// </summary>
    public void Migrate()
    {
        using SqliteConnection connection = _context.OpenConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        bool sellerProductExists = TableExists(connection, transaction, "SellerProduct");
        if (!sellerProductExists)
        {
            CreateSellerProductTable(connection, transaction);
        }
        else
        {
            bool sellerProductIdIsText = IsSellerProductIdText(connection, transaction);
            if (!sellerProductIdIsText)
            {
                RecreateSellerProductTable(connection, transaction);
            }
        }

        CreateIndexes(connection, transaction);
        transaction.Commit();
    }

    private static bool TableExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $tableName;";
        command.Parameters.AddWithValue("$tableName", tableName);
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }

    private static bool IsSellerProductIdText(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA table_info(SellerProduct);";
        using SqliteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), "SellerProductId", StringComparison.OrdinalIgnoreCase))
            {
                string declaredType = reader.GetString(2);
                return string.Equals(declaredType, "TEXT", StringComparison.OrdinalIgnoreCase);
            }
        }

        return false;
    }

    private static void RecreateSellerProductTable(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            CREATE TABLE SellerProduct_migration (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SellerName TEXT NOT NULL,
                ProductId INTEGER NOT NULL,
                SellerProductId TEXT NOT NULL,
                FOREIGN KEY (ProductId) REFERENCES Product (Id)
            );

            INSERT INTO SellerProduct_migration
                (Id, SellerName, ProductId, SellerProductId)
            SELECT Id, SellerName, ProductId, CAST(SellerProductId AS TEXT)
            FROM SellerProduct;

            DROP TABLE SellerProduct;
            ALTER TABLE SellerProduct_migration RENAME TO SellerProduct;
            """;
        command.ExecuteNonQuery();
    }

    private static void CreateSellerProductTable(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            CREATE TABLE SellerProduct (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SellerName TEXT NOT NULL,
                ProductId INTEGER NOT NULL,
                SellerProductId TEXT NOT NULL,
                FOREIGN KEY (ProductId) REFERENCES Product (Id)
            );
            """;
        command.ExecuteNonQuery();
    }

    private static void CreateIndexes(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            CREATE UNIQUE INDEX IF NOT EXISTS UX_SellerProduct_SellerName_SellerProductId
                ON SellerProduct (SellerName, SellerProductId);

            CREATE UNIQUE INDEX IF NOT EXISTS UX_SellerProduct_SellerName_ProductId
                ON SellerProduct (SellerName, ProductId);

            CREATE INDEX IF NOT EXISTS IX_SellerProduct_ProductId
                ON SellerProduct (ProductId);
            """;
        command.ExecuteNonQuery();
    }
}
