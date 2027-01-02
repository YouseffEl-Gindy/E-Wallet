using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EWallet.BankSimulator;

/// <summary>Where the webhooks go, and the secret that signs them. A class and not a record, so the secret is never printed by accident.</summary>
internal sealed class WebhookTarget(Uri address, string secret)
{
    public Uri Address { get; } = address;

    public string Secret { get; } = secret;
}

/// <param name="Reference">The wallet's ID of its transaction.</param>
/// <param name="BankReference">The bank's own name for the request.</param>
/// <param name="Status">Approved or Failed.</param>
/// <param name="OccurredAt">When the status became final.</param>
internal sealed record Webhook(Guid Reference, string BankReference, string Status, DateTimeOffset OccurredAt);

/// <summary>
/// Sends the final result of a Pending request when it is due, one webhook at a time (TDR-010). In between it rests, and
/// doesn't touch the database (TDR-008).
/// </summary>
internal sealed class WebhookSender(
    IServiceScopeFactory scopes,
    IHttpClientFactory http,
    WebhookTarget target,
    WebhookSignal signal,
    IHostApplicationLifetime app,
    TimeProvider time,
    ILogger<WebhookSender> logger) : BackgroundService
{
    public const string ClientName = "BankWebhook";

    private const string SignatureHeader = "X-Signature";

    private static readonly TimeSpan _pauseAfterError = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitForAppAsync(stoppingToken);
        while (true)
        {
            DateTimeOffset? nextDueAt;
            try
            {
                nextDueAt = await SendDueAsync(stoppingToken);
            }
            catch (Exception error)
            {
                // A query that is cancelled because the app stops can end with a SqlException. That is a normal stop too.
                stoppingToken.ThrowIfCancellationRequested();

                // Without this, one database problem would stop the whole app.
                logger.LogError(error, "The bank's webhooks couldn't be read or saved. The next try is in {Pause}.", _pauseAfterError);
                nextDueAt = time.GetUtcNow() + _pauseAfterError;
            }

            await RestAsync(nextDueAt, stoppingToken);
        }
    }

    /// <summary>The webhooks go to this same app, so nobody would answer them before it has started.</summary>
    private async Task WaitForAppAsync(CancellationToken cancellationToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var registration = app.ApplicationStarted.Register(started.SetResult);
        await started.Task.WaitAsync(cancellationToken);
    }

    /// <returns>When the next webhook is due, or null if none is waiting.</returns>
    private async Task<DateTimeOffset?> SendDueAsync(CancellationToken cancellationToken)
    {
        // Before looking: a request that is saved from now on sets it again.
        signal.Clear();
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<BankSimulatorDbContext>();
        while (true)
        {
            var next = await database.Requests
                .Where(request => request.WebhookTriedAt == null && ScenarioRules.WithWebhook.Contains(request.Scenario))
                .OrderBy(request => request.FinalAt).ThenBy(request => request.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (next?.FinalAt is not { } dueAt)
            {
                return null;
            }

            var now = time.GetUtcNow();
            if (now <= dueAt)
            {
                return dueAt;
            }

            // Saved before sending. If the app stops in the middle, the webhook is lost and never sent twice: each one is
            // tried once, and the reconciliation finds a lost one (TDR-010).
            next.WebhookTriedAt = now;
            await database.SaveChangesAsync(cancellationToken);

            next.WebhookResult = await SendAsync(next, dueAt, cancellationToken);
            // The result is known, so it is saved even if the app is stopping.
            await database.SaveChangesAsync(CancellationToken.None);
        }
    }

    private async Task<WebhookResult> SendAsync(BankRequest request, DateTimeOffset dueAt, CancellationToken cancellationToken)
    {
        // What the scenario decided, also if an admin has changed the stored status since then.
        var webhook = new Webhook(request.Reference, request.BankReference, request.Scenario.FinalStatus().ToString(), dueAt);
        // The signature belongs to exactly these bytes, so they are the ones that are sent.
        var body = JsonSerializer.SerializeToUtf8Bytes(webhook, JsonSerializerOptions.Web);
        using var message = new HttpRequestMessage(HttpMethod.Post, target.Address);
        message.Content = new ByteArrayContent(body);
        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        message.Headers.Add(SignatureHeader, WebhookSignature.Of(body, target.Secret));

        try
        {
            using var client = http.CreateClient(ClientName);
            using var answer = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (answer.IsSuccessStatusCode)
            {
                logger.LogInformation("The webhook of {Reference} was delivered.", request.Reference);
                return WebhookResult.Delivered;
            }

            logger.LogWarning(
                "The webhook of {Reference} got the answer {StatusCode}. It isn't sent again.", request.Reference, (int)answer.StatusCode);
            return WebhookResult.ErrorAnswer;
        }
        // HttpClient also reports its timeout as a cancellation.
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(error, "The webhook of {Reference} got no answer. It isn't sent again.", request.Reference);
            return WebhookResult.NoAnswer;
        }
    }

    /// <summary>Until a new webhook is saved, or the next one is due.</summary>
    private async Task RestAsync(DateTimeOffset? nextDueAt, CancellationToken cancellationToken)
    {
        using var rest = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await Task.WhenAny(signal.WaitAsync(rest.Token), WaitUntilDueAsync(nextDueAt, rest.Token));
        // Ends the other one of the two.
        await rest.CancelAsync();
        cancellationToken.ThrowIfCancellationRequested();
    }

    private Task WaitUntilDueAsync(DateTimeOffset? dueAt, CancellationToken cancellationToken)
    {
        if (dueAt is not { } moment)
        {
            return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        // One millisecond more, because a timer counts only whole ones, and at the moment itself the status is still Pending.
        var left = moment - time.GetUtcNow() + TimeSpan.FromMilliseconds(1);
        return Task.Delay(left > TimeSpan.Zero ? left : TimeSpan.Zero, time, cancellationToken);
    }
}
