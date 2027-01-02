using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EWallet.Integration.Tests;

/// <summary>
/// The clock stands still, and only the tests move it. To prove that a webhook isn't sent, a test sends another one that is due
/// later and waits for it: the webhooks go out one after another, so the missing one would have arrived before.
/// </summary>
public sealed class WebhookTests(RunningApp app) : IClassFixture<RunningApp>, IAsyncLifetime
{
    private static readonly TimeSpan _oneMoment = TimeSpan.FromMilliseconds(1);

    private readonly HttpClient _bank = app.CreateBankClient();
    private HttpClient? _admin;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private HttpClient Admin => _admin ?? throw new InvalidOperationException("The admin isn't logged in.");

    public async ValueTask InitializeAsync()
    {
        app.Clock.Stop();
        app.Webhooks.Answer = (_, _) => Task.CompletedTask;
        _admin = await app.CreateAdminAsync();
    }

    public ValueTask DisposeAsync()
    {
        _bank.Dispose();
        _admin?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory(DisplayName = "T012-AC-01: one signed webhook with the final status arrives after the chosen delay, and not before")]
    [InlineData("PendingThenApproved", 300, "Approved")]
    [InlineData("PendingThenFailed", 300, "Failed")]
    [InlineData("PendingThenApproved", 0, "Approved")]
    public async Task Arrives_after_the_delay(string scenario, int seconds, string status)
    {
        await ChooseAsync(scenario, seconds);

        await AssertArrivesAfterAsync(app, TimeSpan.FromSeconds(seconds), status);
    }

    [Fact(DisplayName = "T012-AC-02: with nothing chosen, an Approved webhook arrives after 5 seconds")]
    public async Task Default()
    {
        await using var fresh = new RunningApp();
        fresh.Clock.Stop();
        await fresh.InitializeAsync();

        await AssertArrivesAfterAsync(fresh, TimeSpan.FromSeconds(5), "Approved");
    }

    [Theory(DisplayName = "T012-AC-03: under \"Webhook fails\", Approve and Fail, no webhook is sent")]
    [InlineData("WebhookFails")]
    [InlineData("Approve")]
    [InlineData("Fail")]
    public async Task Sends_nothing(string scenario)
    {
        await ChooseAsync(scenario, 10);
        var reference = Guid.NewGuid();
        await AskAsync(_bank, reference);

        await SendAnotherAsync();

        Assert.Empty(app.Webhooks.Of(reference));
        Assert.Equal(["never"], await ReadTryAsync(app.Database, reference));
    }

    [Theory(DisplayName = "T012-AC-05: a webhook that gets an error or no answer isn't sent again, and doesn't stop the next one")]
    [InlineData("error", "ErrorAnswer")]
    [InlineData("redirect", "ErrorAnswer")]
    [InlineData("lost connection", "NoAnswer")]
    [InlineData("silence", "NoAnswer")]
    public async Task Tried_once(string problem, string result)
    {
        await ChooseAsync("PendingThenApproved", 10);
        var failing = Guid.NewGuid();
        var next = Guid.NewGuid();
        app.Webhooks.Answer = (webhook, context) => webhook.Reference == failing ? FailAsync(context) : Task.CompletedTask;
        await AskAsync(_bank, failing);
        await AskAsync(_bank, next);

        app.Clock.Move(TimeSpan.FromSeconds(10) + _oneMoment);

        await app.Webhooks.WaitForAsync(next);
        Assert.Equal([result], await ReadTryAsync(app.Database, failing));
        await WaitForTryAsync(app.Database, next, "Delivered");
        app.Clock.Move(TimeSpan.FromHours(1));
        await SendAnotherAsync();
        Assert.Single(app.Webhooks.Of(failing));
        Assert.Single(app.Webhooks.Of(next));

        Task FailAsync(HttpContext context)
        {
            switch (problem)
            {
                case "error":
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    return Task.CompletedTask;
                case "redirect":
                    // The same method and body again, so a sender that follows it would arrive twice.
                    context.Response.Redirect(app.Webhooks.Address, permanent: false, preserveMethod: true);
                    return Task.CompletedTask;
                case "lost connection":
                    context.Abort();
                    return Task.CompletedTask;
                default:
                    // Until the sender gives up.
                    return Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }

    [Fact(DisplayName = "T012-AC-06: a webhook that was due while the app was stopped is sent, but only when the app can already answer")]
    public async Task Due_while_the_app_was_stopped()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        await using var webhooks = await WebhookReceiver.StartAsync(clock);
        var reference = Guid.NewGuid();
        await using (var first = new WalletApp(database.ConnectionString, clock: clock) { WebhookUrlSetting = webhooks.Address })
        {
            using var bank = first.CreateBankClient();
            await AskAsync(bank, reference);
        }

        clock.Move(TimeSpan.FromHours(1));
        Assert.Empty(webhooks.Of(reference));
        var start = new SlowStart();
        var startedOnArrival = false;
        webhooks.Answer = (_, _) =>
        {
            startedOnArrival = start.IsDone;
            return Task.CompletedTask;
        };

        await using var second = new WalletApp(database.ConnectionString, clock: clock) { WebhookUrlSetting = webhooks.Address };
        await using var slow = second.WithWebHostBuilder(
            builder => builder.ConfigureTestServices(services => services.AddSingleton<IHostedService>(start)));
        slow.CreateClient();

        await webhooks.WaitForAsync(reference);
        await WaitForTryAsync(database, reference, "Delivered");
        // The webhook goes to this same app. Sent any earlier, nobody would answer it.
        Assert.True(startedOnArrival);
        Assert.Single(webhooks.Of(reference));
    }

    [Fact(DisplayName = "TDR-010: a webhook that was interrupted when the app stopped isn't sent a second time")]
    public async Task Interrupted()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        await using var webhooks = await WebhookReceiver.StartAsync(clock);
        webhooks.Answer = (_, context) =>
            Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
        var interrupted = Guid.NewGuid();
        await using (var first = new WalletApp(database.ConnectionString, clock: clock) { WebhookUrlSetting = webhooks.Address })
        {
            using var bank = first.CreateBankClient();
            await AskAsync(bank, interrupted);
            clock.Move(TimeSpan.FromSeconds(6));
            await webhooks.WaitForAsync(interrupted);
        }

        webhooks.Answer = (_, _) => Task.CompletedTask;
        await using var second = new WalletApp(database.ConnectionString, clock: clock) { WebhookUrlSetting = webhooks.Address };
        using var bankLater = second.CreateBankClient();
        var next = Guid.NewGuid();
        await AskAsync(bankLater, next);
        clock.Move(TimeSpan.FromSeconds(6));

        await webhooks.WaitForAsync(next);
        Assert.Single(webhooks.Of(interrupted));
        Assert.Equal(["unknown"], await ReadTryAsync(database, interrupted));
    }

    [Theory(DisplayName = "T012-AC-07: changing a stored status never sends a webhook")]
    [InlineData("PendingThenApproved", 1)]
    [InlineData("WebhookFails", 0)]
    [InlineData("Approve", 0)]
    public async Task Changed_status(string scenario, int webhooksBefore)
    {
        await ChooseAsync(scenario, 10);
        var reference = Guid.NewGuid();
        await AskAsync(_bank, reference);
        await SendAnotherAsync();
        Assert.Equal(webhooksBefore, app.Webhooks.Of(reference).Count);

        foreach (var status in new[] { "Failed", "Approved", "Pending" })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Admin.ChangeStatusAsync(reference, status)).StatusCode);
        }

        await SendAnotherAsync();
        Assert.Equal(webhooksBefore, app.Webhooks.Of(reference).Count);
    }

    [Theory(DisplayName = "T012-AC-07: a webhook that waits behind a slow one still has the scenario's status after the stored one is changed")]
    [InlineData("Failed")]
    [InlineData("Pending")]
    public async Task Changed_before_it_is_sent(string status)
    {
        await ChooseAsync("PendingThenApproved", 10);
        var slow = Guid.NewGuid();
        var waiting = Guid.NewGuid();
        var answerNow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Webhooks.Answer = (webhook, _) => webhook.Reference == slow ? answerNow.Task : Task.CompletedTask;
        await AskAsync(_bank, slow);
        await AskAsync(_bank, waiting);
        app.Clock.Move(TimeSpan.FromSeconds(10) + _oneMoment);
        await app.Webhooks.WaitForAsync(slow);

        Assert.Equal(HttpStatusCode.NoContent, (await Admin.ChangeStatusAsync(waiting, status)).StatusCode);
        answerNow.SetResult();

        Assert.Equal("Approved", (await app.Webhooks.WaitForAsync(waiting)).Json.GetProperty("status").GetString());
        Assert.Equal(status, (await (await _bank.LookUpAsync(waiting)).ReadBankAnswerAsync()).Status);
    }

    [Fact(DisplayName = "T012-AC-08: when nothing is due, the sender doesn't query the database")]
    public async Task Rests_when_nothing_is_due()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        await using var webhooks = await WebhookReceiver.StartAsync(clock);
        var logs = new RecordedLogs();
        await using var resting = new WalletApp(database.ConnectionString, logs, clock) { WebhookUrlSetting = webhooks.Address };
        using var bank = resting.CreateBankClient();

        // The check at the start, and then nothing for a whole day.
        await WaitForChecksAsync(1);
        clock.Move(TimeSpan.FromDays(1));
        await AssertRestsAsync(1);

        // Requests without a webhook don't wake it up.
        await database.QueryAsync("UPDATE bank_simulator.Settings SET Scenario = 1");
        await AskAsync(bank, Guid.NewGuid());
        await database.QueryAsync("UPDATE bank_simulator.Settings SET Scenario = 5");
        await AskAsync(bank, Guid.NewGuid());
        clock.Move(TimeSpan.FromDays(1));
        await AssertRestsAsync(1);

        // A new webhook wakes it up once, to see when it is due.
        await database.QueryAsync("UPDATE bank_simulator.Settings SET Scenario = 3, WebhookDelaySeconds = 300");
        var reference = Guid.NewGuid();
        await AskAsync(bank, reference);
        await WaitForChecksAsync(2);
        clock.Move(TimeSpan.FromSeconds(300));
        await AssertRestsAsync(2);

        // One check finds the webhook, and one more finds that there is no other.
        clock.Move(_oneMoment);
        await webhooks.WaitForAsync(reference);
        await WaitForChecksAsync(4);
        clock.Move(TimeSpan.FromDays(1));
        await AssertRestsAsync(4);

        Assert.DoesNotContain(logs.Lines, line => line.Contains(WalletApp.WebhookSecret));

        async Task WaitForChecksAsync(int count)
        {
            await WaitUntilAsync(() => Task.FromResult(CountChecks(logs) >= count), $"The sender didn't check {count} times.");
            await AssertRestsAsync(count);
        }

        // That nothing happens can only be seen by waiting a little. The clock has already passed every moment that matters.
        async Task AssertRestsAsync(int count)
        {
            await Task.Delay(300, Cancellation);
            Assert.Equal(count, CountChecks(logs));
        }
    }

    [Fact(DisplayName = "TDR-008: when the database fails, the sender goes on later, and the app keeps running")]
    public async Task Database_fails()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        await using var webhooks = await WebhookReceiver.StartAsync(clock);
        var logs = new RecordedLogs();
        await using var unlucky = new WalletApp(database.ConnectionString, logs, clock) { WebhookUrlSetting = webhooks.Address };
        using var bank = unlucky.CreateBankClient();
        var reference = Guid.NewGuid();
        await AskAsync(bank, reference);

        await database.QueryAsync("EXEC sp_rename 'bank_simulator.Requests', 'Hidden'");
        clock.Move(TimeSpan.FromSeconds(6));
        await WaitUntilAsync(
            () => Task.FromResult(logs.Lines.Any(line => line.StartsWith("Error EWallet.BankSimulator.WebhookSender", StringComparison.Ordinal))),
            "The error isn't in the log.");
        await database.QueryAsync("EXEC sp_rename 'bank_simulator.Hidden', 'Requests'");
        Assert.Empty(webhooks.Of(reference));

        clock.Move(TimeSpan.FromSeconds(30) + _oneMoment);
        await webhooks.WaitForAsync(reference);
        Assert.Equal("Approved", (await (await bank.LookUpAsync(reference)).ReadBankAnswerAsync()).Status);
    }

    [Fact(DisplayName = "TDR-008: when the app stops while the sender waits for the database, it is a normal stop and not an error")]
    public async Task Stops_during_a_query()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        var logs = new RecordedLogs();
        await using (var stopping = new WalletApp(database.ConnectionString, logs, clock))
        {
            using var bank = stopping.CreateBankClient();
            await AskAsync(bank, Guid.NewGuid());
            await WaitUntilAsync(() => Task.FromResult(CountChecks(logs) >= 1), "The sender didn't check.");

            await using var connection = new SqlConnection(database.ConnectionString);
            await connection.OpenAsync(Cancellation);
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(Cancellation);
            await using var tableLock = new SqlCommand(
                "SELECT COUNT(*) FROM bank_simulator.Requests WITH (TABLOCKX, HOLDLOCK)", connection, transaction);
            await tableLock.ExecuteScalarAsync(Cancellation);
            clock.Move(TimeSpan.FromSeconds(6));
            await WaitUntilAsync(
                async () => await database.QueryAsync("""
                    SELECT COUNT(*) FROM sys.dm_tran_locks WHERE request_status = 'WAIT' AND resource_database_id = DB_ID()
                    """) is not ["0"],
                "The sender doesn't wait for the locked table.");

            await stopping.DisposeAsync();
        }

        Assert.DoesNotContain(logs.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal)
            || line.StartsWith("Error Microsoft.Extensions.Hosting", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "TDR-008: a request that was saved although the bank got an error still sends its webhook in time")]
    public async Task Saved_with_an_error()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        await using var webhooks = await WebhookReceiver.StartAsync(clock);
        var logs = new RecordedLogs();
        var lostAnswer = new LostAnswer();
        await using var original = new WalletApp(database.ConnectionString, logs, clock) { WebhookUrlSetting = webhooks.Address };
        await using var unlucky = original.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services
            .AddSingleton(lostAnswer).AddSingleton(typeof(IDbContextOptionsConfiguration<>), typeof(LostAnswerConfiguration<>))));
        using var bank = unlucky.CreateBankClient();
        // After the check at the start, only the request itself can wake up the sender.
        await WaitUntilAsync(() => Task.FromResult(CountChecks(logs) >= 1), "The sender didn't check.");
        var reference = Guid.NewGuid();

        lostAnswer.IsNext = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await bank.AskBankAsync(reference)).StatusCode);
        clock.Move(TimeSpan.FromSeconds(6));

        await webhooks.WaitForAsync(reference);
    }

    [Theory(DisplayName = "TDR-010: the database refuses a webhook that the scenario doesn't send, one before its time, and a result without a try")]
    [InlineData("PendingThenApproved", "WebhookTriedAt = DATEADD(second, -1, FinalAt)")]
    [InlineData("PendingThenApproved", "WebhookTriedAt = FinalAt")]
    [InlineData("PendingThenApproved", "WebhookResult = 1")]
    [InlineData("PendingThenApproved", "WebhookTriedAt = DATEADD(second, 1, FinalAt), WebhookResult = 4")]
    [InlineData("WebhookFails", "WebhookTriedAt = DATEADD(second, 1, FinalAt)")]
    [InlineData("Approve", "WebhookTriedAt = ReceivedAt")]
    public async Task Database_refuses_a_wrong_try(string scenario, string change)
    {
        await ChooseAsync(scenario, 300);
        var reference = Guid.NewGuid();
        await AskAsync(_bank, reference);

        var error = await Assert.ThrowsAsync<SqlException>(
            () => app.Database.QueryAsync($"UPDATE bank_simulator.Requests SET {change} WHERE Reference = '{reference}'"));

        Assert.Contains("CK_Requests_Webhook", error.Message);
    }

    /// <summary>
    /// Two requests, one moment after the other. At the moment when the first webhook is there, the second isn't due yet.
    /// </summary>
    private static async Task AssertArrivesAfterAsync(RunningApp app, TimeSpan delay, string status)
    {
        using var bank = app.CreateBankClient();
        var earlier = Guid.NewGuid();
        var later = Guid.NewGuid();
        await AskAsync(bank, earlier);
        Assert.Empty(app.Webhooks.Of(earlier));
        app.Clock.Move(_oneMoment);
        var bankReference = await AskAsync(bank, later);
        var dueAt = app.Clock.GetUtcNow() + delay;
        app.Clock.Move(delay);
        await app.Webhooks.WaitForAsync(earlier);
        await WaitForTryAsync(app.Database, earlier, "Delivered");

        Assert.Empty(app.Webhooks.Of(later));
        app.Clock.Move(_oneMoment);
        var webhook = await app.Webhooks.WaitForAsync(later);
        await WaitForTryAsync(app.Database, later, "Delivered");

        Assert.Equal(dueAt + _oneMoment, webhook.ArrivedAt);
        Assert.Equal(["bankReference", "occurredAt", "reference", "status"], webhook.Json.EnumerateObject().Select(field => field.Name).Order());
        Assert.Equal(later, webhook.Reference);
        Assert.Equal(bankReference, webhook.Json.GetProperty("bankReference").GetString());
        Assert.Equal(status, webhook.Json.GetProperty("status").GetString());
        Assert.Equal(dueAt, webhook.Json.GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal("application/json", webhook.ContentType);
        Assert.Equal(
            Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(WalletApp.WebhookSecret), webhook.Body)), webhook.Signature);

        Assert.Single(app.Webhooks.Of(earlier));
        Assert.Single(app.Webhooks.Of(later));
    }

    /// <summary>How many times the sender has looked for the next webhook.</summary>
    private static int CountChecks(RecordedLogs logs) => logs.Lines.Count(line => line.Contains("Database.Command.CommandExecuted")
        && line.Contains("SELECT TOP(1)") && line.Contains("[WebhookTriedAt] IS NULL"));

    /// <returns>The bank's own reference.</returns>
    private static async Task<string> AskAsync(HttpClient bank, Guid reference) =>
        (await (await bank.AskBankAsync(reference)).ReadBankAnswerAsync()).BankReference;

    /// <summary>"never", "unknown" when the app was stopped during the try, or the result.</summary>
    private static Task<List<string>> ReadTryAsync(TestDatabase database, Guid reference) => database.QueryAsync($"""
        SELECT CASE WHEN WebhookTriedAt IS NULL THEN 'never' WHEN WebhookResult IS NULL THEN 'unknown'
            ELSE CHOOSE(WebhookResult, 'Delivered', 'ErrorAnswer', 'NoAnswer') END
        FROM bank_simulator.Requests WHERE Reference = '{reference}'
        """);

    private static Task WaitForTryAsync(TestDatabase database, Guid reference, string result) => WaitUntilAsync(
        async () => (await ReadTryAsync(database, reference)).SequenceEqual([result]), $"The result {result} wasn't saved.");

    private static async Task WaitUntilAsync(Func<Task<bool>> isTrue, string problem)
    {
        for (var attempt = 0; !await isTrue(); attempt++)
        {
            Assert.True(attempt < 500, problem);
            await Task.Delay(20, Cancellation);
        }
    }

    private async Task ChooseAsync(string scenario, int webhookDelaySeconds) =>
        Assert.Equal(HttpStatusCode.OK, (await Admin.ChooseAsync(scenario, webhookDelaySeconds)).StatusCode);

    /// <summary>A webhook that is due after all the others, and waits until it is there.</summary>
    private async Task SendAnotherAsync()
    {
        await ChooseAsync("PendingThenApproved", 10);
        var reference = Guid.NewGuid();
        await AskAsync(_bank, reference);
        app.Clock.Move(TimeSpan.FromSeconds(10) + _oneMoment);
        await app.Webhooks.WaitForAsync(reference);
    }

    /// <summary>Another part of the app that needs time to start.</summary>
    private sealed class SlowStart : IHostedService
    {
        public bool IsDone { get; private set; }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(500, cancellationToken);
            IsDone = true;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
