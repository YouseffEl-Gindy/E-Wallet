using System.Net;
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

    [Fact(DisplayName = "T008-AC-01: a customer sees the total, held and available balance of their own wallet, and available = total - held")]
    public async Task Shows_the_balance()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync(10005);
        using var other = await app.CreateCustomerWithMoneyAsync(500);
        var withdrawal = Guid.NewGuid();
        Assert.Equal("""{"balanceMinor":10005,"heldMinor":0,"availableMinor":10005}""", await ReadBalanceAsync(customer));

        await app.InUnitAsync(ledger => ledger.PlaceHoldAsync(withdrawal, customer.Wallet.LedgerAccountId, 3005, Cancellation));
        Assert.Equal("""{"balanceMinor":10005,"heldMinor":3005,"availableMinor":7000}""", await ReadBalanceAsync(customer));
        Assert.Equal("""{"balanceMinor":500,"heldMinor":0,"availableMinor":500}""", await ReadBalanceAsync(other));

        await app.InUnitAsync(ledger => ledger.CaptureHoldAsync(withdrawal, Cancellation));
        Assert.Equal("""{"balanceMinor":7000,"heldMinor":0,"availableMinor":7000}""", await ReadBalanceAsync(customer));
    }

    [Fact(DisplayName = "T008-AC-01: a new wallet shows a balance of 0")]
    public async Task Shows_an_empty_balance()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();

        Assert.Equal("""{"balanceMinor":0,"heldMinor":0,"availableMinor":0}""", await ReadBalanceAsync(customer));
    }

    [Fact(DisplayName = "T008-AC-07: a branch and an admin get 403 on the balance, and someone who isn't logged in gets 401")]
    public async Task Balance_is_only_for_customers()
    {
        var (branch, _) = await app.CreateBranchAsync();
        using var loggedInBranch = branch;
        using var admin = await app.CreateAdminAsync();
        using var nobody = app.CreateBrowser();

        await Problem.AssertAsync(await branch.GetAsync("/api/wallet", Cancellation), HttpStatusCode.Forbidden, "forbidden");
        await Problem.AssertAsync(await admin.GetAsync("/api/wallet", Cancellation), HttpStatusCode.Forbidden, "forbidden");
        await Problem.AssertAsync(await nobody.GetAsync("/api/wallet", Cancellation), HttpStatusCode.Unauthorized, "unauthorized");
    }

    private static async Task<string> ReadBalanceAsync(CustomerWithMoney customer)
    {
        var answer = await customer.Browser.GetAsync("/api/wallet", Cancellation);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return await answer.Content.ReadAsStringAsync(Cancellation);
    }
}
