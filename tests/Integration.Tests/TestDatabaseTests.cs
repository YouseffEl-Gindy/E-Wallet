namespace EWallet.Integration.Tests;

public sealed class TestDatabaseTests
{
    [Fact(DisplayName = "T001-AC-10: a test database has its own name and is deleted afterwards")]
    public async Task Test_database_is_deleted()
    {
        var database = await TestDatabase.CreateAsync();
        var countDatabase = $"SELECT COUNT(*) FROM sys.databases WHERE name = '{database.Name}'";
        await using (var app = new WalletApp(database.ConnectionString))
        {
            app.CreateClient();
        }

        Assert.StartsWith(TestDatabase.NamePrefix, database.Name);
        Assert.Equal(["1"], await TestDatabase.QueryServerAsync(countDatabase));

        await database.DisposeAsync();

        Assert.Equal(["0"], await TestDatabase.QueryServerAsync(countDatabase));
    }

    [Fact(DisplayName = "TDR-015: cleaning up works when nothing could be created, so only the real error is shown")]
    public async Task Cleanup_works_when_nothing_was_created()
    {
        await new RunningApp().DisposeAsync();
        await new UnitOfWorkTests.Tables().DisposeAsync();
    }
}
