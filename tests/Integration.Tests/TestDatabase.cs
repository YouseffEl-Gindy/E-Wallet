using System.Diagnostics;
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

    /// <summary>
    /// A query of the test itself. Its connections have their own name, so they are never shared with the app: after
    /// <see cref="LoseConnectionAsync"/>, a dead connection of the app can come back for a moment.
    /// </summary>
    public Task<List<string>> QueryAsync(string sql) =>
        QueryAsync(new SqlConnectionStringBuilder(ConnectionString) { ApplicationName = "Test" }.ConnectionString, sql);

    public static Task<List<string>> QueryServerAsync(string sql) => QueryAsync(ConnectionTo("master"), sql);

    /// <summary>
    /// Ends this connection's session on the server, and waits until it is really gone. It looks for the connection's own
    /// ID, because SQL Server gives the number of an ended session to the next one.
    /// </summary>
    public static async Task LoseConnectionAsync(SqlConnection connection)
    {
        var session = connection.ServerProcessId;
        var id = (await QueryServerAsync($"SELECT connection_id FROM sys.dm_exec_connections WHERE session_id = {session}"))[0];
        await QueryServerAsync($"KILL {session}");

        var time = Stopwatch.StartNew();
        while ((await QueryServerAsync($"SELECT connection_id FROM sys.dm_exec_connections WHERE connection_id = '{id}'")).Count > 0)
        {
            Assert.True(time.Elapsed < TimeSpan.FromSeconds(10), "SQL Server didn't end the connection within 10 seconds.");
            await Task.Delay(20);
        }
    }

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
