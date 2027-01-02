namespace EWallet.Integration.Tests;

public sealed class StartupTests
{
    private const string AllTables = """
        SELECT s.name + ':' + t.name FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
        ORDER BY s.name, t.name
        """;

    [Fact(DisplayName = "T001-AC-05: starting on an empty database creates seven schemas, each with its own migrations history")]
    public async Task Startup_creates_every_schema()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new WalletApp(database.ConnectionString);

        app.CreateClient();

        Assert.Equal(
            ["bank:__EFMigrationsHistory", "bank_simulator:__EFMigrationsHistory", "identity:__EFMigrationsHistory", "ledger:__EFMigrationsHistory",
             "reconciliation:__EFMigrationsHistory", "transactions:__EFMigrationsHistory", "wallets:__EFMigrationsHistory"],
            (await database.QueryAsync(AllTables)).Where(table => table.EndsWith(":__EFMigrationsHistory", StringComparison.Ordinal)));
    }

    [Fact(DisplayName = "T001-AC-06: starting again on the same database works and changes nothing")]
    public async Task Second_startup_changes_nothing()
    {
        const string appliedMigrations = """
            SELECT MigrationId FROM bank.__EFMigrationsHistory UNION ALL SELECT MigrationId FROM bank_simulator.__EFMigrationsHistory
            UNION ALL SELECT MigrationId FROM [identity].__EFMigrationsHistory
            UNION ALL SELECT MigrationId FROM ledger.__EFMigrationsHistory UNION ALL SELECT MigrationId FROM reconciliation.__EFMigrationsHistory
            UNION ALL SELECT MigrationId FROM transactions.__EFMigrationsHistory UNION ALL SELECT MigrationId FROM wallets.__EFMigrationsHistory
            ORDER BY MigrationId
            """;
        await using var database = await TestDatabase.CreateAsync();
        await using (var first = new WalletApp(database.ConnectionString))
        {
            first.CreateClient();
        }

        var tablesBefore = await database.QueryAsync(AllTables);
        var migrationsBefore = await database.QueryAsync(appliedMigrations);

        await using var second = new WalletApp(database.ConnectionString);
        second.CreateClient();

        Assert.NotEmpty(migrationsBefore);
        Assert.Equal(migrationsBefore, await database.QueryAsync(appliedMigrations));
        Assert.Equal(tablesBefore, await database.QueryAsync(AllTables));
    }
}
