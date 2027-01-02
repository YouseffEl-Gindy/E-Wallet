using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EWallet.Integration.Tests;

/// <summary>Calls the simulated bank: like the wallet with the secret key, and like an admin who chooses the answers.</summary>
internal static class Bank
{
    public const string Requests = "/bank-simulator/requests";

    public const string Settings = "/api/bank-simulator/settings";

    public const string LatestRequests = "/api/bank-simulator/requests";

    private const string KeyHeader = "X-Api-Key";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>A client like the wallet's: no cookies and no antiforgery token, only the key.</summary>
    public static HttpClient CreateBankClient(this RunningApp app, string? key = WalletApp.BankKey) => app.CreateClient().WithKey(key);

    public static HttpClient CreateBankClient(this WebApplicationFactory<Program> app) => app.CreateClient().WithKey(WalletApp.BankKey);

    public static Task<HttpResponseMessage> AskBankAsync(
        this HttpClient bank, Guid? reference, string? type = "Deposit", long? amountMinor = 10000) =>
        bank.PostAsJsonAsync(Requests, new { reference, type, amountMinor }, Cancellation);

    public static Task<HttpResponseMessage> LookUpAsync(this HttpClient bank, Guid reference) =>
        bank.GetAsync($"{Requests}/{reference}", Cancellation);

    public static Task<HttpResponseMessage> ChooseAsync(this HttpClient admin, string? scenario, int? webhookDelaySeconds = null) =>
        admin.PutAsJsonAsync(Settings, new { scenario, webhookDelaySeconds }, Cancellation);

    public static Task<HttpResponseMessage> ChangeStatusAsync(this HttpClient admin, Guid reference, string? status) =>
        admin.PutAsJsonAsync($"{LatestRequests}/{reference}/status", new { status }, Cancellation);

    /// <summary>The status and the bank's own reference, from an answer of one of the bank's two addresses.</summary>
    public static async Task<(string Status, string BankReference)> ReadBankAnswerAsync(this HttpResponseMessage answer)
    {
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return (body.GetProperty("status").GetString()!, body.GetProperty("bankReference").GetString()!);
    }

    private static HttpClient WithKey(this HttpClient client, string? key)
    {
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add(KeyHeader, key);
        }

        return client;
    }
}
