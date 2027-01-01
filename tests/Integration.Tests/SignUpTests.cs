using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace EWallet.Integration.Tests;

public sealed class SignUpTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Address = "/api/customers";

    private const string EverythingSaved = """
        SELECT CONCAT('user ', Id, ' ', UserName, ' ', NationalId) FROM [identity].AspNetUsers
        UNION ALL SELECT CONCAT('role ', UserId, ' ', RoleId) FROM [identity].AspNetUserRoles
        UNION ALL SELECT CONCAT('wallet ', Id, ' ', PhoneNumber, ' ', LedgerAccountId) FROM wallets.Wallets
        UNION ALL SELECT CONCAT('account ', Id, ' ', Balance) FROM ledger.Accounts
        ORDER BY 1
        """;

    private static int _last;

    private readonly HttpClient _client = app.CreateClient();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "T004-AC-01: a sign-up creates one customer, one wallet and one ledger account with a balance of 0")]
    public async Task Creates_the_customer_and_the_wallet()
    {
        var before = (await app.Database.QueryAsync(EverythingSaved)).Count;
        var phone = NewPhone();
        var nationalId = NewNationalId();

        var answer = await SignUpAsync(phone, nationalId);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal($$"""{"phoneNumber":"{{phone}}"}""", await answer.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal([$"{nationalId} Customer 2 0 0"], await app.Database.QueryAsync($"""
            SELECT CONCAT(u.NationalId, ' ', r.Name, ' ', a.Kind, ' ', a.Balance, ' ', a.HeldAmount)
            FROM [identity].AspNetUsers u
            JOIN [identity].AspNetUserRoles ur ON ur.UserId = u.Id
            JOIN [identity].AspNetRoles r ON r.Id = ur.RoleId
            JOIN wallets.Wallets w ON w.PhoneNumber = u.UserName
            JOIN ledger.Accounts a ON a.Id = w.LedgerAccountId
            WHERE u.UserName = '{phone}'
            """));
        // One user, one role, one wallet, one ledger account, and nothing else.
        Assert.Equal(before + 4, (await app.Database.QueryAsync(EverythingSaved)).Count);
    }

    [Fact(DisplayName = "AU-11: a sign-up doesn't log the customer in")]
    public async Task Does_not_log_in()
    {
        var answer = await SignUpAsync(NewPhone(), NewNationalId());

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.False(answer.Headers.Contains("Set-Cookie"));
    }

    [Theory(DisplayName = "T004-AC-02, AC-03: a phone number already used is rejected with 409 in every form, and nothing is saved")]
    [InlineData("0", "0")]
    [InlineData("0", "+20")]
    [InlineData("+20", "0020")]
    [InlineData("0020", "0")]
    public async Task Refuses_a_used_phone_number(string first, string second)
    {
        var number = NewPhone()[1..];
        Assert.Equal(HttpStatusCode.OK, (await SignUpAsync(first + number, NewNationalId())).StatusCode);
        Assert.Equal(["0" + number], await app.Database.QueryAsync($"SELECT PhoneNumber FROM wallets.Wallets WHERE PhoneNumber LIKE '%{number}'"));

        await AssertRefusedAsync(HttpStatusCode.Conflict, "phone_number_used", () => SignUpAsync(second + number, NewNationalId()));
    }

    [Fact(DisplayName = "T004-AC-05: a national ID number already used is rejected with 409, and nothing is saved")]
    public async Task Refuses_a_used_national_id()
    {
        var nationalId = NewNationalId();
        Assert.Equal(HttpStatusCode.OK, (await SignUpAsync(NewPhone(), nationalId)).StatusCode);

        await AssertRefusedAsync(HttpStatusCode.Conflict, "national_id_used", () => SignUpAsync(NewPhone(), nationalId));
    }

    [Theory(DisplayName = "T004-AC-04 to AC-07: a wrong field is rejected with 400 and named, and nothing is saved")]
    [InlineData("phoneNumber", "01312345678", "29901011234567", "abcdefgh")]
    [InlineData("nationalId", "01512345678", null, "abcdefgh")]
    [InlineData("nationalId", "01512345678", "2990101123456", "abcdefgh")]
    [InlineData("password", "01512345678", "29901011234567", "abcdefg")]
    [InlineData("password", "01512345678", "29901011234567", "        ")]
    public async Task Refuses_a_wrong_field(string field, string? phone, string? nationalId, string? password)
    {
        var problem = await AssertRefusedAsync(HttpStatusCode.BadRequest, "invalid_input", () => SignUpAsync(phone, nationalId, password));

        Assert.Equal([field], problem.GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }

    [Theory(DisplayName = "T004-AC-07: a password of 8 lowercase letters is accepted, and so is one with spaces in it")]
    [InlineData("aaaaaaaa")]
    [InlineData("       a")]
    public async Task Accepts_a_simple_password_of_8_characters(string password)
    {
        Assert.Equal(HttpStatusCode.OK, (await SignUpAsync(NewPhone(), NewNationalId(), password)).StatusCode);
    }

    [Fact(DisplayName = "T004-AC-08: when the wallet can't be created, no account is left behind")]
    public async Task Failed_wallet_leaves_nothing_behind()
    {
        // A wallet without a customer should never exist. Here it makes the last step of the sign-up fail.
        var phone = NewPhone();
        await app.Database.QueryAsync($"INSERT wallets.Wallets (PhoneNumber, LedgerAccountId) VALUES ('{phone}', -1)");

        await AssertRefusedAsync(HttpStatusCode.InternalServerError, "internal_server_error", () => SignUpAsync(phone, NewNationalId()));
    }

    [Theory(DisplayName = "T004-AC-09: sign-ups at the same moment with the same phone number or national ID create one account")]
    [InlineData(true, "phone_number_used")]
    [InlineData(false, "national_id_used")]
    public async Task One_account_at_the_same_moment(bool samePhone, string code)
    {
        for (var round = 0; round < 5; round++)
        {
            var phone = NewPhone();
            var nationalId = NewNationalId();
            var before = (await app.Database.QueryAsync(EverythingSaved)).Count;

            var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
                SignUpAsync(samePhone ? phone : NewPhone(), samePhone ? NewNationalId() : nationalId))));

            Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
            foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.OK))
            {
                await AssertProblemAsync(refused, HttpStatusCode.Conflict, code);
            }

            Assert.Equal(before + 4, (await app.Database.QueryAsync(EverythingSaved)).Count);
        }
    }

    [Fact(DisplayName = "T004-AC-10: the answers and the logs never show the password or the national ID, and only a hash is saved")]
    public async Task Secrets_are_never_shown()
    {
        const string password = "my-secret-password";
        using var logs = new RecordedLogs();
        await using var recorded = new WalletApp(app.Database.ConnectionString, logs);
        using var client = recorded.CreateClient();
        var nationalIds = new List<string>();
        var answers = new List<HttpResponseMessage>();
        for (var round = 0; round < 5; round++)
        {
            // At the same moment, so that the database itself refuses some of them: its error names the repeated value.
            var nationalId = NewNationalId();
            nationalIds.Add(nationalId);
            answers.AddRange(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
                SignUpAsync(NewPhone(), nationalId, password, client)))));
        }

        answers.Add(await SignUpAsync("wrong", nationalIds[0], password, client));
        answers.Add(await client.PostAsync(
            Address, Json($$"""{"nationalId": {{nationalIds[0]}}, "password": "{{password}}" """), Cancellation));

        List<string> shown = [.. logs.Lines];
        foreach (var answer in answers)
        {
            shown.Add(answer.Headers + await answer.Content.ReadAsStringAsync(Cancellation));
        }

        Assert.NotEmpty(logs.Lines);
        Assert.All([password, .. nationalIds], secret =>
            Assert.DoesNotContain(shown, text => text.Contains(secret, StringComparison.OrdinalIgnoreCase)));

        var saved = Assert.Single(await app.Database.QueryAsync(
            $"SELECT (SELECT * FROM [identity].AspNetUsers WHERE NationalId = '{nationalIds[0]}' FOR JSON PATH)"));
        Assert.Contains("PasswordHash", saved);
        Assert.DoesNotContain(password, saved);
    }

    [Theory(DisplayName = "T004-AC-11: every error is a ProblemDetails answer with a code")]
    [InlineData("POST", Address, "{ this isn't JSON", "application/json", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("POST", Address, "", "application/json", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("POST", Address, "null", "application/json", HttpStatusCode.BadRequest, "bad_request")]
    [InlineData("POST", Address, "{}", "application/json", HttpStatusCode.BadRequest, "invalid_input")]
    [InlineData("POST", Address, "a=b", "text/plain", HttpStatusCode.UnsupportedMediaType, "unsupported_media_type")]
    [InlineData("PUT", Address, "{}", "application/json", HttpStatusCode.MethodNotAllowed, "method_not_allowed")]
    [InlineData("POST", "/api/nothing-here", "{}", "application/json", HttpStatusCode.NotFound, "not_found")]
    public async Task Every_error_has_a_code(
        string method, string address, string body, string contentType, HttpStatusCode status, string code)
    {
        using var request = new HttpRequestMessage(new(method), address) { Content = new StringContent(body, Encoding.UTF8, contentType) };

        await AssertRefusedAsync(status, code, () => _client.SendAsync(request, Cancellation));
    }

    [Theory(DisplayName = "BR-15: the database itself refuses a repeated phone number, national ID or ledger account")]
    [InlineData("UPDATE wallets.Wallets SET PhoneNumber = '01000000000'", "IX_Wallets_PhoneNumber")]
    [InlineData("UPDATE wallets.Wallets SET LedgerAccountId = 5", "IX_Wallets_LedgerAccountId")]
    [InlineData("UPDATE [identity].AspNetUsers SET NationalId = '29901011234567'", "IX_AspNetUsers_NationalId")]
    [InlineData("UPDATE [identity].AspNetUsers SET NormalizedUserName = '01000000000'", "UserNameIndex")]
    public async Task Database_refuses_repeated_values(string sql, string index)
    {
        await SignUpAsync(NewPhone(), NewNationalId());
        await SignUpAsync(NewPhone(), NewNationalId());

        var error = await Assert.ThrowsAsync<SqlException>(() => app.Database.QueryAsync(sql));

        Assert.Contains(index, error.Message);
    }

    private static string NewPhone() => $"010{Interlocked.Increment(ref _last):00000000}";

    private static string NewNationalId() => $"299{Interlocked.Increment(ref _last):00000000000}";

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private Task<HttpResponseMessage> SignUpAsync(
        string? phoneNumber, string? nationalId, string? password = "abcdefgh", HttpClient? client = null) =>
        (client ?? _client).PostAsJsonAsync(Address, new { phoneNumber, nationalId, password }, Cancellation);

    private async Task<JsonElement> AssertRefusedAsync(HttpStatusCode status, string code, Func<Task<HttpResponseMessage>> send)
    {
        var before = await app.Database.QueryAsync(EverythingSaved);

        var problem = await AssertProblemAsync(await send(), status, code);

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
        return problem;
    }

    private static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage answer, HttpStatusCode status, string code)
    {
        Assert.Equal(status, answer.StatusCode);
        Assert.Equal("application/problem+json", answer.Content.Headers.ContentType?.MediaType);
        var problem = await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        return problem;
    }
}
