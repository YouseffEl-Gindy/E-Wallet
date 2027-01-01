using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

public sealed class ApiProtectionTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Users = "SELECT UserName FROM [identity].AspNetUsers ORDER BY 1";

    private const string Customer = """{"phoneNumber": "01012345678", "nationalId": "29901011234567", "password": "abcdefgh"}""";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "T005-AC-04: every endpoint refuses a request without a login, except the ones on the list in AC-AU-04")]
    public async Task Only_the_listed_endpoints_are_open()
    {
        // The list in AC-AU-04 (PRD-007). Add an endpoint here only if it is on that list.
        string[] listed = ["GET /api/antiforgery", "GET /health", "POST /api/customers", "POST /api/login"];
        await using var scope = app.CreateScope();
        var endpoints = scope.ServiceProvider.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(method => (Method: method, Address: "/" + endpoint.RoutePattern.RawText!.TrimStart('/'))));
        using var browser = app.CreateBrowser();
        var open = new List<string>();
        var closed = new List<string>();

        foreach (var (method, address) in endpoints)
        {
            using var request = new HttpRequestMessage(new(method), address);
            if (method != "GET")
            {
                request.Content = Json("{}");
            }

            var answer = await browser.SendAsync(request, Cancellation);
            var refused = answer.StatusCode == HttpStatusCode.Unauthorized
                && (await answer.Content.ReadAsStringAsync(Cancellation)).Contains("\"code\":\"unauthorized\"");
            (refused ? closed : open).Add($"{method} {address}");
        }

        Assert.Equal(listed, open.Order(StringComparer.Ordinal));
        Assert.Contains("GET /api/me", closed);
        Assert.Contains("POST /api/logout", closed);
    }

    [Theory(DisplayName = "T005-AC-05: a request that changes something without a valid antiforgery token is refused with 400 and changes nothing")]
    [InlineData(null)]
    [InlineData("wrong")]
    [InlineData("of another browser")]
    public async Task Refuses_a_request_without_a_valid_token(string? token)
    {
        using var browser = app.CreateBrowser();
        if (token == "of another browser")
        {
            // This client has no cookie that belongs to the token, like a page of another site.
            token = await GetTokenAsync(browser);
        }

        var before = await app.Database.QueryAsync(Users);
        using var client = app.CreateClient();
        foreach (var address in new[] { "/api/customers", "/api/login" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = Json(Customer) };
            if (token is not null)
            {
                request.Headers.Add(AntiforgeryTokenHandler.Header, token);
            }

            var answer = await client.SendAsync(request, Cancellation);

            await Problem.AssertAsync(answer, HttpStatusCode.BadRequest, "invalid_antiforgery_token");
            Assert.False(answer.Headers.Contains("Set-Cookie"));
        }

        Assert.Equal(before, await app.Database.QueryAsync(Users));
    }

    [Fact(DisplayName = "T005-AC-05: a logout without a valid token is refused, and so is a token from before the login")]
    public async Task Token_belongs_to_the_session()
    {
        const string customer = """{"phoneNumber": "01112345678", "nationalId": "29901011234568", "password": "abcdefgh"}""";
        await using var ownApp = new WalletApp(app.Database.ConnectionString);
        using var browser = ownApp.CreateDefaultClient(new Uri("https://localhost"), new CookieContainerHandler());
        var before = await GetTokenAsync(browser);
        Assert.Equal(HttpStatusCode.OK, (await PostAsync("/api/customers", before, customer)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync("/api/login", before, customer)).StatusCode);

        await Problem.AssertAsync(await PostAsync("/api/logout", null), HttpStatusCode.BadRequest, "invalid_antiforgery_token");
        await Problem.AssertAsync(await PostAsync("/api/logout", before), HttpStatusCode.BadRequest, "invalid_antiforgery_token");
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/api/me", Cancellation)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync("/api/logout", await GetTokenAsync(browser))).StatusCode);

        async Task<HttpResponseMessage> PostAsync(string address, string? token, string body = "{}")
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = Json(body) };
            if (token is not null)
            {
                request.Headers.Add(AntiforgeryTokenHandler.Header, token);
            }

            return await browser.SendAsync(request, Cancellation);
        }
    }

    [Fact(DisplayName = "TDR-018: a broken form without a token is refused with 400, not 500")]
    public async Task Refuses_a_broken_form()
    {
        using var content = new StringContent("broken");
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data");
        using var client = app.CreateClient();

        var answer = await client.PostAsync("/api/login", content, Cancellation);

        await Problem.AssertAsync(answer, HttpStatusCode.BadRequest, "invalid_antiforgery_token");
    }

    [Fact(DisplayName = "T005-AC-05: the token is never kept in a cache, and its cookie is protected")]
    public async Task Token_is_not_cached()
    {
        using var browser = app.CreateBrowser();

        var answer = await browser.GetAsync(AntiforgeryTokenHandler.Address, Cancellation);

        Assert.True(answer.Headers.CacheControl?.NoStore);
        var cookie = Assert.Single(answer.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<string> GetTokenAsync(HttpClient client) =>
        await AntiforgeryTokenHandler.ReadTokenAsync(await client.GetAsync(AntiforgeryTokenHandler.Address, Cancellation), Cancellation);
}
