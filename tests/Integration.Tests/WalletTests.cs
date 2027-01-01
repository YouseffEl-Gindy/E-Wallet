using EWallet.Shared;
using EWallet.Wallets.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

public sealed class WalletTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string WalletsAndAccounts = """
        SELECT CONCAT('wallet ', PhoneNumber) FROM wallets.Wallets UNION ALL SELECT CONCAT('account ', Id) FROM ledger.Accounts ORDER BY 1
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "TDR-003: a wallet is found by its phone number, with its own ledger account")]
    public async Task Finds_a_wallet()
    {
        await using var scope = app.CreateScope();
        var wallets = scope.ServiceProvider.GetRequiredService<IWallets>();
        await scope.ServiceProvider.GetRequiredService<UnitOfWork>().ExecuteAsync(async () =>
        {
            await wallets.CreateAsync("01000000001", Cancellation);
            await wallets.CreateAsync("01000000002", Cancellation);
        }, Cancellation);

        var wallet = await wallets.FindAsync("01000000002", Cancellation);

        Assert.NotNull(wallet);
        Assert.Equal(
            [$"{wallet.Id} {wallet.LedgerAccountId}"],
            await app.Database.QueryAsync("SELECT CONCAT(Id, ' ', LedgerAccountId) FROM wallets.Wallets WHERE PhoneNumber = '01000000002'"));
        Assert.Null(await wallets.FindAsync("01000000003", Cancellation));
    }

    [Fact(DisplayName = "TDR-012: a wallet outside a unit of work is refused, because its ledger account could be left alone")]
    public async Task Refuses_a_wallet_outside_a_unit_of_work()
    {
        var before = await app.Database.QueryAsync(WalletsAndAccounts);
        await using var scope = app.CreateScope();
        var wallets = scope.ServiceProvider.GetRequiredService<IWallets>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => wallets.CreateAsync("01000000004", Cancellation));

        Assert.Contains("unit of work", error.Message);
        Assert.Equal(before, await app.Database.QueryAsync(WalletsAndAccounts));
    }
}
