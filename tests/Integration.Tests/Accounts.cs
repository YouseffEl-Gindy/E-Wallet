using System.Net;
using System.Net.Http.Json;

namespace EWallet.Integration.Tests;

/// <summary>Creates accounts and logs in through the API, like the web app does.</summary>
internal static class Accounts
{
    public const string Password = "abcdefgh";

    private static int _last;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static string NewPhone() => $"012{Interlocked.Increment(ref _last):00000000}";

    public static string NewCode() => $"Branch-{Interlocked.Increment(ref _last)}";

    public static string NationalIdOf(string phone) => $"299{phone}";

    public static async Task<string> SignUpAsync(this HttpClient browser)
    {
        var phoneNumber = NewPhone();
        var answer = await browser.PostAsJsonAsync(
            "/api/customers", new { phoneNumber, nationalId = NationalIdOf(phoneNumber), password = Password }, Cancellation);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return phoneNumber;
    }

    public static Task<HttpResponseMessage> LogInAsync(this HttpClient browser, string? phoneNumber, string? password = Password) =>
        browser.PostAsJsonAsync("/api/login", new { phoneNumber, password }, Cancellation);

    public static Task<HttpResponseMessage> LogInAsStaffAsync(this HttpClient browser, string? userName, string? password = Password) =>
        browser.PostAsJsonAsync("/api/staff/login", new { userName, password }, Cancellation);

    /// <summary>A new browser where the admin is logged in.</summary>
    public static async Task<HttpClient> CreateAdminAsync(this RunningApp app)
    {
        var browser = app.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsStaffAsync(WalletApp.AdminName, WalletApp.AdminPassword)).StatusCode);
        return browser;
    }

    /// <summary>A new branch, and a new browser where it is logged in.</summary>
    public static async Task<(HttpClient Browser, string Code)> CreateBranchAsync(this RunningApp app)
    {
        using var admin = await app.CreateAdminAsync();
        var code = NewCode();
        Assert.Equal(HttpStatusCode.OK, (await admin.AddBranchAsync(code)).StatusCode);
        var browser = app.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsStaffAsync(code)).StatusCode);
        return (browser, code);
    }

    /// <summary>A new customer, and a new browser where they are logged in.</summary>
    public static async Task<(HttpClient Browser, string Phone)> CreateCustomerAsync(this RunningApp app)
    {
        var browser = app.CreateBrowser();
        var phone = await browser.SignUpAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsync(phone)).StatusCode);
        return (browser, phone);
    }

    public static Task<HttpResponseMessage> AddBranchAsync(this HttpClient browser, string? code, string? password = Password) =>
        browser.PostAsJsonAsync("/api/branches", new { code, password }, Cancellation);

    public static Task<HttpResponseMessage> DisableBranchAsync(this HttpClient browser, string code) =>
        browser.PostAsync($"/api/branches/{code}/disable", null, Cancellation);

    public static async Task AssertLoggedInAsync(this HttpClient browser, string userName, string role)
    {
        var answer = await browser.GetAsync("/api/me", Cancellation);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal($$"""{"userName":"{{userName}}","role":"{{role}}"}""", await answer.Content.ReadAsStringAsync(Cancellation));
    }

    public static async Task AssertLoggedOutAsync(this HttpClient browser) =>
        await Problem.AssertAsync(await browser.GetAsync("/api/me", Cancellation), HttpStatusCode.Unauthorized, "unauthorized");
}
