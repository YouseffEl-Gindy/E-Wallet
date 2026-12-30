using Microsoft.Data.SqlClient;

namespace EWallet.Integration.Tests;

/// <summary>
/// A database with a random name on a real SQL Server (TDR-015). It starts empty,
/// and disposing deletes it. The random name means it can never be the development database.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public const string NamePrefix = "EWallet_Test_";

    private static readonly string Server = Environment.GetEnvironmentVariable("EWALLET_TEST_SQLSERVER")
        ?? @"Server=.\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True";

    private TestDatabase()
    {
    }

    public string Name { get; } = NamePrefix + Guid.NewGuid().ToString("N");

    public string ConnectionString => ConnectionTo(Name);

    public static async Task<TestDatabase> CreateAsync()
    {
        var database = new TestDatabase();
        await QueryServerAsync($"CREATE DATABASE [{database.Name}]");
        return database;
    }

    public Task<List<string>> QueryAsync(string sql) => QueryAsync(ConnectionString, sql);

    public static Task<List<string>> QueryServerAsync(string sql) => QueryAsync(ConnectionTo("master"), sql);

    public async Task DropAsync() => await QueryServerAsync($"""
        IF DB_ID('{Name}') IS NOT NULL
        BEGIN
            ALTER DATABASE [{Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            DROP DATABASE [{Name}];
        END
        """);

    public async ValueTask DisposeAsync() => await DropAsync();

    private static string ConnectionTo(string database) =>
        new SqlConnectionStringBuilder(Server) { InitialCatalog = database }.ConnectionString;

    private static async Task<List<string>> QueryAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetValue(0).ToString()!);
        }

        return rows;
    }
}
