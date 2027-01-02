namespace EWallet.Integration.Tests;

public sealed class StartupFailureTests
{
    [Fact(DisplayName = "T001-AC-09: without a connection string the app doesn't start, and the error names the setting")]
    public async Task Missing_connection_string_stops_startup()
    {
        await using var app = new WalletApp(connectionString: null);

        var error = Assert.ThrowsAny<Exception>(app.CreateClient);

        Assert.Contains("ConnectionStrings:Wallet", error.ToString());
    }

    [Theory(DisplayName = "T011 How 6: without the bank's key the app doesn't start, and the error names the setting")]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Missing_bank_key_stops_startup(string? key)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new WalletApp(database.ConnectionString) { BankKeySetting = key };

        var error = Assert.ThrowsAny<Exception>(app.CreateClient);

        Assert.Contains("Bank:ApiKey", error.ToString());
    }

    [Fact(DisplayName = "T001 How 12: a failed migration stops the app from starting")]
    public async Task Failed_migration_stops_startup()
    {
        await using var database = await TestDatabase.CreateAsync();
        await TestDatabase.QueryServerAsync($"ALTER DATABASE [{database.Name}] SET READ_ONLY;");
        await using var app = new WalletApp(database.ConnectionString);

        var error = Assert.ThrowsAny<Exception>(app.CreateClient);

        Assert.Contains("read-only", error.ToString());
    }
}
