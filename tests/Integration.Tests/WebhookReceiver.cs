using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace EWallet.Integration.Tests;

/// <param name="Body">Exactly the bytes that arrived.</param>
/// <param name="Signature">The header, or empty without one.</param>
/// <param name="ArrivedAt">By the clock of the app.</param>
public sealed record ReceivedWebhook(byte[] Body, string? ContentType, string Signature, DateTimeOffset ArrivedAt)
{
    public JsonElement Json { get; } = JsonSerializer.Deserialize<JsonElement>(Body);

    public Guid Reference => Json.GetProperty("reference").GetGuid();
}

/// <summary>A small real server that stands for the wallet. It keeps every webhook that arrives, and answers as the test chooses.</summary>
public sealed class WebhookReceiver : IAsyncDisposable
{
    private readonly ConcurrentQueue<ReceivedWebhook> _received = new();
    private readonly WebApplication _server;

    private WebhookReceiver(TimeProvider clock)
    {
        var builder = WebApplication.CreateEmptyBuilder(new());
        builder.WebHost.UseKestrelCore().UseUrls("http://127.0.0.1:0");
        _server = builder.Build();
        _server.Run(async context =>
        {
            using var body = new MemoryStream();
            await context.Request.Body.CopyToAsync(body, context.RequestAborted);
            var webhook = new ReceivedWebhook(
                body.ToArray(), context.Request.ContentType, context.Request.Headers["X-Signature"].ToString(), clock.GetUtcNow());
            _received.Enqueue(webhook);
            await Answer(webhook, context);
        });
    }

    /// <summary>200 unless the test chooses something else.</summary>
    public Func<ReceivedWebhook, HttpContext, Task> Answer { get; set; } = (_, _) => Task.CompletedTask;

    public string Address => _server.Urls.Single() + "/webhook";

    public static async Task<WebhookReceiver> StartAsync(TimeProvider clock)
    {
        var receiver = new WebhookReceiver(clock);
        await receiver._server.StartAsync();
        return receiver;
    }

    public IReadOnlyList<ReceivedWebhook> Of(Guid reference) => [.. _received.Where(webhook => webhook.Reference == reference)];

    /// <summary>The first webhook of this request, as soon as it is there.</summary>
    public async Task<ReceivedWebhook> WaitForAsync(Guid reference)
    {
        var time = Stopwatch.StartNew();
        while (true)
        {
            if (Of(reference) is [var first, ..])
            {
                return first;
            }

            Assert.True(time.Elapsed < TimeSpan.FromSeconds(30), "The webhook didn't arrive.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
