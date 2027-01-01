using System.Net.Http.Json;
using System.Text.Json;

namespace EWallet.Integration.Tests;

/// <summary>Does what the web app does: gets an antiforgery token and sends it with every request that changes something (TDR-018).</summary>
internal sealed class AntiforgeryTokenHandler : DelegatingHandler
{
    public const string Address = "/api/antiforgery";

    public const string Header = "RequestVerificationToken";

    // The first answer sets a cookie that belongs to every later token, so the first two requests can't run together.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    public static async Task<string> ReadTokenAsync(HttpResponseMessage answer, CancellationToken cancellationToken)
    {
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("token").GetString()!;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method != HttpMethod.Get)
        {
            await _oneAtATime.WaitAsync(cancellationToken);
            try
            {
                using var ask = new HttpRequestMessage(HttpMethod.Get, new Uri(request.RequestUri!, Address));
                using var answer = await base.SendAsync(ask, cancellationToken);
                request.Headers.Add(Header, await ReadTokenAsync(answer, cancellationToken));
            }
            finally
            {
                _oneAtATime.Release();
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }

    protected override void Dispose(bool disposing)
    {
        _oneAtATime.Dispose();
        base.Dispose(disposing);
    }
}
