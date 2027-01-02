using System.Net;
using System.Text.Json;
using EWallet.Ledger.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

/// <summary>Checks what the operations have saved.</summary>
internal static class SavedState
{
    private const string Everything = """
        SELECT CONCAT('transaction ', Id, ' ', WalletId, ' ', Status) FROM transactions.Transactions
        UNION ALL SELECT CONCAT('account ', Id, ' ', Balance, ' ', HeldAmount) FROM ledger.Accounts
        UNION ALL SELECT CONCAT('entry ', Id, ' ', TransactionId) FROM ledger.JournalEntries
        UNION ALL SELECT CONCAT('line ', Id, ' ', AccountId, ' ', Side, ' ', AmountMinor) FROM ledger.EntryLines
        UNION ALL SELECT CONCAT('message ', Id, ' ', TransactionId, ' ', Status) FROM bank.OutboxMessages
        ORDER BY 1
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static Task<List<string>> ReadEverythingAsync(this RunningApp app) => app.Database.QueryAsync(Everything);

    /// <summary>The request gets this error, and nothing at all is saved or changed.</summary>
    public static async Task<JsonElement> AssertRefusedAsync(
        this RunningApp app, HttpStatusCode status, string code, Func<Task<HttpResponseMessage>> send)
    {
        var before = await app.ReadEverythingAsync();

        var problem = await Problem.AssertAsync(await send(), status, code);

        Assert.Equal(before, await app.ReadEverythingAsync());
        return problem;
    }

    public static IEnumerable<string> FieldsOf(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Order();

    public static Task<AccountBalance> GetBalanceAsync(this RunningApp app, CustomerWithMoney customer) =>
        app.GetBalanceAsync(customer.Wallet.LedgerAccountId);

    public static Task<AccountBalance> GetBankBalanceAsync(this RunningApp app) => app.GetBalanceAsync(ILedger.CompanyBankAccountId);

    /// <summary>Debits = credits, every balance is the sum of its lines, and the company owes what it has (AC-GEN-06).</summary>
    public static async Task AssertLedgerIsRightAsync(this RunningApp app) => Assert.Equal(["0", "0", "0"], await app.Database.QueryAsync("""
        SELECT SUM(IIF(Side = 1, AmountMinor, -AmountMinor)) FROM ledger.EntryLines
        UNION ALL SELECT SUM(IIF(Kind = 1, Balance, -Balance)) FROM ledger.Accounts
        UNION ALL SELECT COUNT(*) FROM (
            SELECT a.Id FROM ledger.Accounts a LEFT JOIN ledger.EntryLines l ON l.AccountId = a.Id GROUP BY a.Id, a.Balance
            HAVING a.Balance <> ISNULL(SUM(IIF(l.Side = a.Kind, l.AmountMinor, -l.AmountMinor)), 0)) wrong
        """));

    private static async Task<AccountBalance> GetBalanceAsync(this RunningApp app, long account)
    {
        await using var scope = app.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ILedger>().GetBalanceAsync(account, Cancellation);
    }
}
