using Microsoft.Data.Sqlite;

namespace CatalogConsolidation.Data;

/// <summary>
/// Opens parameterized SQLite connections with referential integrity enabled.
/// </summary>
public sealed class CatalogDbContext
{
    /// <summary>
    /// Creates a database context for the supplied path.
    /// </summary>
    /// <param name="databasePath">SQLite database path.</param>
    public CatalogDbContext(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        DatabasePath = databasePath;
    }

    /// <summary>
    /// Gets the configured SQLite database path.
    /// </summary>
    public string DatabasePath { get; }

    /// <summary>
    /// Opens a SQLite connection and enables foreign keys.
    /// </summary>
    /// <returns>An open SQLite connection.</returns>
    public SqliteConnection OpenConnection()
    {
        SqliteConnectionStringBuilder builder = new()
        {
            DataSource = DatabasePath,
            ForeignKeys = true,
            Pooling = false,
            Mode = SqliteOpenMode.ReadWriteCreate
        };

        SqliteConnection connection = new(builder.ToString());
        connection.Open();

        SqliteCommand foreignKeyCommand = connection.CreateCommand();
        foreignKeyCommand.CommandText = "PRAGMA foreign_keys = ON;";
        foreignKeyCommand.ExecuteNonQuery();

        SqliteCommand journalModeCommand = connection.CreateCommand();
        journalModeCommand.CommandText = "PRAGMA journal_mode = WAL;";
        journalModeCommand.ExecuteNonQuery();

        SqliteCommand busyTimeoutCommand = connection.CreateCommand();
        busyTimeoutCommand.CommandText = "PRAGMA busy_timeout = 5000;";
        busyTimeoutCommand.ExecuteNonQuery();
        return connection;
    }
}
