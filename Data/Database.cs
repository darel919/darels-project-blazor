using Microsoft.Data.Sqlite;

namespace dpOnDotnet.Data;

public sealed class DatabaseOptions
{
    public string Path { get; set; } = ".data/dp.db";
}

public sealed class Database
{
    private readonly string connectionString;

    public Database(string path)
    {
        DatabasePath = System.IO.Path.GetFullPath(path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(DatabasePath)!);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = true,
            DefaultTimeout = 15,
        }.ToString();
    }

    public string DatabasePath { get; }

    public async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }
}
