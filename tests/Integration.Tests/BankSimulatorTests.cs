using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace EWallet.Integration.Tests;

/// <summary>The tests of one class run one after another, so each one can choose how the bank answers.</summary>
public sealed class BankSimulatorTests(RunningApp app) : IClassFixture<RunningApp>, IAsyncLifetime
{
    private const string CountRequests = "SELECT COUNT(*) FROM bank_simulator.Requests";

    private static readonly TimeSpan _oneMoment = TimeSpan.FromTicks(1);

    private readonly HttpClient _bank = app.CreateBankClient();
    private HttpClient? _admin;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private HttpClient Admin => _admin ?? throw new InvalidOperationException("The admin isn't logged in.");

    public async ValueTask InitializeAsync()
    {
        app.Clock.Stop();
        _admin = await app.CreateAdminAsync();
    }

    public ValueTask DisposeAsync()
    {
        _bank.Dispose();
        _admin?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory(DisplayName = "T011-AC-01: Approve answers Approved, and Fail answers Failed")]
    [InlineData("Approve", "Approved")]
    [InlineData("Fail", "Failed")]
    public async Task Answers_at_once(string scenario, string status)
    {
        await ChooseAsync(scenario, 300);
        var reference = Guid.NewGuid();

        var answer = await AskAsync(reference);

        Assert.Equal(status, answer.Status);
        Assert.NotEmpty(answer.BankReference);
        Assert.Equal(answer, await LookUpAsync(reference));
    }

    [Theory(DisplayName = "T011-AC-02: the three Pending scenarios answer Pending, and after the delay the lookup has the final status")]
    [InlineData("PendingThenApproved", "Approved")]
    [InlineData("PendingThenFailed", "Failed")]
    [InlineData("WebhookFails", "Approved")]
    public async Task Answers_later(string scenario, string final)
    {
        await ChooseAsync(scenario, 300);
        var reference = Guid.NewGuid();
        var first = await AskAsync(reference);
        Assert.Equal("Pending", first.Status);

        app.Clock.Move(TimeSpan.FromSeconds(300));
        Assert.Equal(first, await LookUpAsync(reference));

        // A later choice doesn't touch a request that is already there.
        await ChooseAsync("Fail", 0);
        Assert.Equal("Pending", (await LookUpAsync(reference)).Status);
        app.Clock.Move(_oneMoment);
        Assert.Equal((final, first.BankReference), await LookUpAsync(reference));
    }

    [Fact(DisplayName = "T011-AC-02, AC-10: with a delay of 0 the answer is still Pending, and the next lookup has the final status")]
    public async Task Delay_of_zero()
    {
        await ChooseAsync("PendingThenFailed", 0);
        var reference = Guid.NewGuid();

        Assert.Equal("Pending", (await AskAsync(reference)).Status);

        app.Clock.Move(_oneMoment);
        Assert.Equal("Failed", (await LookUpAsync(reference)).Status);
    }

    [Fact(DisplayName = "T011-AC-03: an unavailable bank answers 503 to requests and lookups, also for a known reference, and records nothing")]
    public async Task Unavailable()
    {
        await ChooseAsync("Approve");
        var known = Guid.NewGuid();
        var first = await AskAsync(known);
        await ChooseAsync("BankUnavailable");
        var before = await app.Database.QueryAsync(CountRequests);
        var reference = Guid.NewGuid();

        await AssertUnavailableAsync(_bank.AskBankAsync(reference));
        await AssertUnavailableAsync(_bank.AskBankAsync(known));
        await AssertUnavailableAsync(_bank.LookUpAsync(reference));
        await AssertUnavailableAsync(_bank.LookUpAsync(known));

        Assert.Equal(before, await app.Database.QueryAsync(CountRequests));
        await ChooseAsync("Approve");
        Assert.Equal(first, await LookUpAsync(known));
        await Problem.AssertAsync(await _bank.LookUpAsync(reference), HttpStatusCode.NotFound, "not_found");

        static async Task AssertUnavailableAsync(Task<HttpResponseMessage> call) =>
            await Problem.AssertAsync(await call, HttpStatusCode.ServiceUnavailable, "service_unavailable");
    }

    [Theory(DisplayName = "T011-AC-04: requests with different amounts and types get the same answer")]
    [InlineData("Approve", "Approved")]
    [InlineData("Fail", "Failed")]
    [InlineData("PendingThenApproved", "Pending")]
    [InlineData("PendingThenFailed", "Pending")]
    [InlineData("WebhookFails", "Pending")]
    [InlineData("BankUnavailable", null)]
    public async Task Answer_never_depends_on_the_request(string scenario, string? status)
    {
        await ChooseAsync(scenario, 300);

        foreach (var type in new[] { "Deposit", "Withdrawal" })
        {
            foreach (var amountMinor in new[] { 1, 100, 10005, 5_000_000, long.MaxValue })
            {
                var answer = await _bank.AskBankAsync(Guid.NewGuid(), type, amountMinor);
                if (status is null)
                {
                    Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
                }
                else
                {
                    Assert.Equal(status, (await answer.ReadBankAnswerAsync()).Status);
                }
            }
        }
    }

    [Fact(DisplayName = "T011-AC-05: the same reference again returns the stored record, also under another scenario and with other fields")]
    public async Task Same_reference_again()
    {
        await ChooseAsync("Approve");
        var reference = Guid.NewGuid();
        var first = await AskAsync(reference);
        await ChooseAsync("Fail");

        var second = await (await _bank.AskBankAsync(reference, "Withdrawal", 1)).ReadBankAnswerAsync();

        Assert.Equal(first, second);
        Assert.Equal(["Deposit 10000"], await app.Database.QueryAsync(
            $"SELECT CASE Type WHEN 1 THEN 'Deposit ' ELSE 'Withdrawal ' END + CAST(AmountMinor AS varchar) FROM bank_simulator.Requests WHERE Reference = '{reference}'"));
    }

    [Theory(DisplayName = "T011-AC-05: the same reference at the same moment creates one record, and every answer is the same")]
    [InlineData("Approve", "Approved")]
    [InlineData("PendingThenApproved", "Pending")]
    public async Task Same_reference_at_the_same_moment(string scenario, string status)
    {
        await ChooseAsync(scenario, 300);
        var reference = Guid.NewGuid();

        // None of them finds the reference when it looks, and then all of them want to save it.
        var calls = await app.AtTheSameMomentAsync(
            "bank_simulator.Requests", [.. Enumerable.Repeat(() => _bank.AskBankAsync(reference), 4)]);

        var answers = await Task.WhenAll(calls.Select(call => call.ReadBankAnswerAsync()));
        Assert.Equal(status, Assert.Single(answers.Distinct()).Status);
        Assert.Equal(["1"], await app.Database.QueryAsync($"{CountRequests} WHERE Reference = '{reference}'"));
    }

    [Fact(DisplayName = "T011-AC-06: a lookup of an unknown reference answers \"not found\"")]
    public async Task Unknown_reference()
    {
        await ChooseAsync("Approve");

        await Problem.AssertAsync(await _bank.LookUpAsync(Guid.NewGuid()), HttpStatusCode.NotFound, "not_found");
    }

    [Fact(DisplayName = "T011-AC-07, AC-08: with nothing chosen, a request is Approved after 5 seconds. A choice stays after a restart")]
    public async Task Default_and_restart()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new MovableClock();
        clock.Stop();
        await using (var first = new WalletApp(database.ConnectionString, clock: clock))
        {
            using var admin = await LogInAsync(first);
            Assert.Equal("""{"scenario":"PendingThenApproved","webhookDelaySeconds":5}""", await ReadSettingsAsync(admin));
            using var bank = CreateBank(first);
            var reference = Guid.NewGuid();
            Assert.Equal("Pending", (await (await bank.AskBankAsync(reference)).ReadBankAnswerAsync()).Status);
            clock.Move(TimeSpan.FromSeconds(5));
            Assert.Equal("Pending", (await (await bank.LookUpAsync(reference)).ReadBankAnswerAsync()).Status);
            clock.Move(_oneMoment);
            Assert.Equal("Approved", (await (await bank.LookUpAsync(reference)).ReadBankAnswerAsync()).Status);

            Assert.Equal(HttpStatusCode.OK, (await admin.ChooseAsync("Fail", 17)).StatusCode);
        }

        await using var second = new WalletApp(database.ConnectionString);
        using var adminLater = await LogInAsync(second);
        Assert.Equal("""{"scenario":"Fail","webhookDelaySeconds":17}""", await ReadSettingsAsync(adminLater));
        using var bankLater = CreateBank(second);
        // Every following request, not only the next one.
        Assert.Equal("Failed", (await (await bankLater.AskBankAsync(Guid.NewGuid())).ReadBankAnswerAsync()).Status);
        Assert.Equal("Failed", (await (await bankLater.AskBankAsync(Guid.NewGuid())).ReadBankAnswerAsync()).Status);

        static async Task<HttpClient> LogInAsync(WalletApp app)
        {
            var browser = app.CreateBrowser();
            Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsStaffAsync(WalletApp.AdminName, WalletApp.AdminPassword)).StatusCode);
            return browser;
        }

        static HttpClient CreateBank(WalletApp app)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", WalletApp.BankKey);
            return client;
        }
    }

    [Theory(DisplayName = "T011-AC-09: a final status can be changed to each status, and then it stays")]
    [InlineData("Approve", "Failed")]
    [InlineData("Approve", "Pending")]
    [InlineData("Approve", "Approved")]
    [InlineData("Fail", "Approved")]
    [InlineData("PendingThenApproved", "Failed")]
    [InlineData("PendingThenFailed", "Pending")]
    public async Task Changes_a_final_status(string scenario, string status)
    {
        await ChooseAsync(scenario, 10);
        var reference = Guid.NewGuid();
        var first = await AskAsync(reference);
        app.Clock.Move(TimeSpan.FromSeconds(10) + _oneMoment);

        Assert.Equal(HttpStatusCode.NoContent, (await Admin.ChangeStatusAsync(reference, status)).StatusCode);

        Assert.Equal((status, first.BankReference), await LookUpAsync(reference));
        app.Clock.Move(TimeSpan.FromSeconds(600));
        Assert.Equal((status, first.BankReference), await LookUpAsync(reference));
        Assert.Equal((status, first.BankReference), await AskAsync(reference));
    }

    [Fact(DisplayName = "T011-AC-09: a request that is still Pending can't be changed, and nothing is saved")]
    public async Task Refuses_to_change_a_pending_request()
    {
        await ChooseAsync("PendingThenApproved", 300);
        var reference = Guid.NewGuid();
        await AskAsync(reference);
        app.Clock.Move(TimeSpan.FromSeconds(300));

        await Problem.AssertAsync(
            await Admin.ChangeStatusAsync(reference, "Failed"), HttpStatusCode.UnprocessableEntity, "bank_request_pending");

        Assert.Equal("Pending", (await LookUpAsync(reference)).Status);
        app.Clock.Move(_oneMoment);
        Assert.Equal("Approved", (await LookUpAsync(reference)).Status);
    }

    [Fact(DisplayName = "T011 How 5: changing an unknown request answers 404, and a wrong status 400")]
    public async Task Refuses_a_wrong_change()
    {
        await ChooseAsync("Approve");
        var reference = Guid.NewGuid();
        await AskAsync(reference);

        await Problem.AssertAsync(await Admin.ChangeStatusAsync(Guid.NewGuid(), "Failed"), HttpStatusCode.NotFound, "not_found");
        foreach (var status in new[] { null, "", "Completed", "2", "failed" })
        {
            var problem = await Problem.AssertAsync(
                await Admin.ChangeStatusAsync(reference, status), HttpStatusCode.BadRequest, "invalid_input");
            Assert.True(problem.GetProperty("errors").TryGetProperty("status", out _));
        }

        Assert.Equal("Approved", (await LookUpAsync(reference)).Status);
    }

    [Theory(DisplayName = "T011-AC-10: delays of 0 and 300 seconds are accepted, and -1 and 301 are rejected with 400")]
    [InlineData(0, true)]
    [InlineData(300, true)]
    [InlineData(-1, false)]
    [InlineData(301, false)]
    public async Task Limits_of_the_delay(int seconds, bool accepted)
    {
        await ChooseAsync("Approve", 42);

        var answer = await Admin.ChooseAsync("Fail", seconds);

        if (accepted)
        {
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Equal($$"""{"scenario":"Fail","webhookDelaySeconds":{{seconds}}}""", await ReadSettingsAsync(Admin));
        }
        else
        {
            var problem = await Problem.AssertAsync(answer, HttpStatusCode.BadRequest, "invalid_input");
            Assert.True(problem.GetProperty("errors").TryGetProperty("webhookDelaySeconds", out _));
            Assert.Equal("""{"scenario":"Approve","webhookDelaySeconds":42}""", await ReadSettingsAsync(Admin));
        }
    }

    [Fact(DisplayName = "TDR-010: the delay is optional, and without it the chosen one stays. A wrong scenario is rejected with 400")]
    public async Task Choice_of_a_scenario()
    {
        await ChooseAsync("Approve", 42);

        var answer = await Admin.ChooseAsync("WebhookFails");

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        const string chosen = """{"scenario":"WebhookFails","webhookDelaySeconds":42}""";
        Assert.Equal(chosen, await answer.Content.ReadAsStringAsync(Cancellation));
        foreach (var scenario in new[] { null, "", "approve", "1", "Approve, Fail" })
        {
            var problem = await Problem.AssertAsync(await Admin.ChooseAsync(scenario, 1), HttpStatusCode.BadRequest, "invalid_input");
            Assert.True(problem.GetProperty("errors").TryGetProperty("scenario", out _));
        }

        Assert.Equal(chosen, await ReadSettingsAsync(Admin));
    }

    [Fact(DisplayName = "T011 How 5: the admin sees the 20 latest requests, newest first, with their status now")]
    public async Task Lists_the_latest_requests()
    {
        await ChooseAsync("Approve");
        for (var number = 1; number <= 20; number++)
        {
            await (await _bank.AskBankAsync(Guid.NewGuid(), "Deposit", number)).ReadBankAnswerAsync();
        }

        await ChooseAsync("PendingThenFailed", 10);
        var newest = Guid.NewGuid();
        var receivedAt = app.Clock.GetUtcNow();
        var (_, bankReference) = await (await _bank.AskBankAsync(newest, "Withdrawal", 21)).ReadBankAnswerAsync();
        app.Clock.Move(TimeSpan.FromSeconds(10) + _oneMoment);

        var list = await Admin.GetFromJsonAsync<JsonElement>(Bank.LatestRequests, Cancellation);

        var rows = list.EnumerateArray().ToList();
        Assert.Equal(Enumerable.Range(2, 20).Reverse().Select(number => (long)number), rows.Select(row => row.GetProperty("amountMinor").GetInt64()));
        Assert.Equal(newest, rows[0].GetProperty("reference").GetGuid());
        Assert.Equal(bankReference, rows[0].GetProperty("bankReference").GetString());
        Assert.Equal("Withdrawal", rows[0].GetProperty("type").GetString());
        Assert.Equal("Failed", rows[0].GetProperty("status").GetString());
        Assert.Equal(receivedAt, rows[0].GetProperty("receivedAt").GetDateTimeOffset());
        Assert.Equal("Approved", rows[1].GetProperty("status").GetString());
    }

    [Theory(DisplayName = "T011-AC-11: without the right key the bank's addresses answer 401 and record nothing")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong")]
    [InlineData(WalletApp.BankKey + "x")]
    public async Task Refuses_a_wrong_key(string? key)
    {
        await ChooseAsync("Approve");
        var known = Guid.NewGuid();
        await AskAsync(known);
        var before = await app.Database.QueryAsync(CountRequests);
        using var stranger = app.CreateBankClient(key);

        await AssertRefusedAsync(stranger.AskBankAsync(Guid.NewGuid()));
        await AssertRefusedAsync(stranger.LookUpAsync(known));
        // A caller without the key doesn't even learn what a right request looks like, or that the bank is down.
        await AssertRefusedAsync(stranger.AskBankAsync(null, null, null));
        await ChooseAsync("BankUnavailable");
        await AssertRefusedAsync(stranger.LookUpAsync(known));

        Assert.Equal(before, await app.Database.QueryAsync(CountRequests));

        static async Task AssertRefusedAsync(Task<HttpResponseMessage> call) =>
            await Problem.AssertAsync(await call, HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact(DisplayName = "T011-AC-11: the bank's key doesn't open the control API or anything else")]
    public async Task Key_opens_only_the_bank()
    {
        foreach (var address in new[] { Bank.Settings, Bank.LatestRequests, "/api/me", "/api/wallet" })
        {
            await Problem.AssertAsync(await _bank.GetAsync(address, Cancellation), HttpStatusCode.Unauthorized, "unauthorized");
        }
    }

    [Theory(DisplayName = "TDR-018: every missing or wrong field of a bank request is named, and nothing is recorded")]
    [InlineData("""{}""", "amountMinor", "reference", "type")]
    [InlineData("""{"reference":"00000000-0000-0000-0000-000000000000","type":"TopUp","amountMinor":0}""", "amountMinor", "reference", "type")]
    [InlineData("""{"reference":"5f0c2a52-0000-4000-8000-000000000001","type":"1","amountMinor":-1}""", "amountMinor", "type")]
    public async Task Refuses_wrong_fields(string body, params string[] fields)
    {
        await ChooseAsync("Approve");
        var before = await app.Database.QueryAsync(CountRequests);

        var answer = await _bank.PostAsync(Bank.Requests, new StringContent(body, Encoding.UTF8, "application/json"), Cancellation);

        var problem = await Problem.AssertAsync(answer, HttpStatusCode.BadRequest, "invalid_input");
        Assert.Equal(fields, problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Order());
        Assert.Equal(before, await app.Database.QueryAsync(CountRequests));
    }

    [Theory(DisplayName = "TDR-010: the database refuses wrong values and a second record of the same reference")]
    [InlineData("IX_Requests_Reference", "INSERT INTO bank_simulator.Requests (Reference, Type, AmountMinor, Scenario, ReceivedAt) SELECT Reference, 1, 1, 1, ReceivedAt FROM bank_simulator.Requests WHERE Reference = '{0}'")]
    [InlineData("CK_Requests_Type", "UPDATE bank_simulator.Requests SET Type = 3 WHERE Reference = '{0}'")]
    [InlineData("CK_Requests_AmountMinor", "UPDATE bank_simulator.Requests SET AmountMinor = 0 WHERE Reference = '{0}'")]
    [InlineData("CK_Requests_Scenario", "UPDATE bank_simulator.Requests SET Scenario = 6 WHERE Reference = '{0}'")]
    [InlineData("CK_Requests_FinalAt", "UPDATE bank_simulator.Requests SET FinalAt = ReceivedAt WHERE Reference = '{0}'")]
    [InlineData("CK_Requests_FinalAt", "UPDATE bank_simulator.Requests SET Scenario = 3 WHERE Reference = '{0}'")]
    [InlineData("CK_Requests_ChangedStatus", "UPDATE bank_simulator.Requests SET ChangedStatus = 4 WHERE Reference = '{0}'")]
    [InlineData("CK_Settings_Scenario", "UPDATE bank_simulator.Settings SET Scenario = 7")]
    [InlineData("CK_Settings_WebhookDelaySeconds", "UPDATE bank_simulator.Settings SET WebhookDelaySeconds = 301")]
    [InlineData("CK_Settings_WebhookDelaySeconds", "UPDATE bank_simulator.Settings SET WebhookDelaySeconds = -1")]
    [InlineData("CK_Settings_Id", "INSERT INTO bank_simulator.Settings (Id, Scenario, WebhookDelaySeconds) VALUES (2, 1, 5)")]
    public async Task Database_refuses_wrong_values(string constraint, string sql)
    {
        await ChooseAsync("Approve", 5);
        var reference = Guid.NewGuid();
        await AskAsync(reference);

        var error = await Assert.ThrowsAsync<SqlException>(() => app.Database.QueryAsync(sql.Replace("{0}", reference.ToString())));

        Assert.Contains(constraint, error.Message);
    }

    private static async Task<string> ReadSettingsAsync(HttpClient admin) => await admin.GetStringAsync(Bank.Settings, Cancellation);

    private async Task ChooseAsync(string scenario, int? webhookDelaySeconds = null) =>
        Assert.Equal(HttpStatusCode.OK, (await Admin.ChooseAsync(scenario, webhookDelaySeconds)).StatusCode);

    private async Task<(string Status, string BankReference)> AskAsync(Guid reference) =>
        await (await _bank.AskBankAsync(reference)).ReadBankAnswerAsync();

    private async Task<(string Status, string BankReference)> LookUpAsync(Guid reference) =>
        await (await _bank.LookUpAsync(reference)).ReadBankAnswerAsync();
}
