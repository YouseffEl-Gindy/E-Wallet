using System.Text;
using System.Text.Json;
using EWallet.Ledger.Contracts;
using EWallet.Shared;
using EWallet.Wallets.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

/// <summary>A logged-in customer, and the wallet behind it.</summary>
internal sealed record CustomerWithMoney(HttpClient Browser, string Phone, WalletInfo Wallet) : IDisposable
{
    public Task<HttpResponseMessage> SendAsync(string? phoneNumber, long? amountMinor, string? key = null) =>
        Browser.SendMoneyAsync(phoneNumber, amountMinor, key);

    public void Dispose() => Browser.Dispose();
}

internal static class CustomersWithMoney
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>A new customer. The money is posted in the ledger like a top-up, but without a transaction.</summary>
    public static async Task<CustomerWithMoney> CreateCustomerWithMoneyAsync(this RunningApp app, long amountMinor = 0)
    {
        var (browser, phone) = await app.CreateCustomerAsync();
        await using var scope = app.CreateScope();
        var wallet = await scope.ServiceProvider.GetRequiredService<IWallets>().FindAsync(phone, Cancellation);
        if (amountMinor > 0)
        {
            await app.InUnitAsync(ledger => ledger.PostAsync(
                Guid.NewGuid(),
                [new(ILedger.CompanyBankAccountId, EntrySide.Debit, amountMinor), new(wallet!.LedgerAccountId, EntrySide.Credit, amountMinor)],
                Cancellation));
        }

        return new(browser, phone, wallet!);
    }

    public static async Task InUnitAsync(this RunningApp app, Func<ILedger, Task> work)
    {
        await using var scope = app.CreateScope();
        await scope.ServiceProvider.GetRequiredService<UnitOfWork>()
            .ExecuteAsync(() => work(scope.ServiceProvider.GetRequiredService<ILedger>()), Cancellation);
    }

    public static Task<HttpResponseMessage> SendMoneyAsync(this HttpClient browser, string? phoneNumber, long? amountMinor, string? key = null) =>
        browser.PostTransferAsync(JsonSerializer.Serialize(new { phoneNumber, amountMinor }), key ?? Guid.NewGuid().ToString());

    public static Task<HttpResponseMessage> TopUpAsync(this HttpClient branch, string? phoneNumber, long? amountMinor, string? key = null) =>
        branch.PostOperationAsync("/api/top-ups", JsonSerializer.Serialize(new { phoneNumber, amountMinor }), key ?? Guid.NewGuid().ToString());

    public static Task<HttpResponseMessage> PostTransferAsync(this HttpClient browser, string body, string? key) =>
        browser.PostOperationAsync("/api/transfers", body, key);

    public static async Task<HttpResponseMessage> PostOperationAsync(this HttpClient browser, string address, string body, string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        return await browser.SendAsync(request, Cancellation);
    }
}
