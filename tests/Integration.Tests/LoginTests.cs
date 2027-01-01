using System.Net;
using System.Text.Json.Nodes;

namespace EWallet.Integration.Tests;

public sealed class LoginTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Password = Accounts.Password;
    private const string WrongPassword = "abcdefgH";
    private const string SessionCookie = ".AspNetCore.Identity.Application";

    private readonly HttpClient _browser = app.CreateBrowser();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "T005-AC-01: the right phone number and password log in, in every accepted form, with the role Customer")]
    [InlineData("0")]
    [InlineData("+20")]
    [InlineData("0020")]
    public async Task Logs_in(string prefix)
    {
        var phone = await _browser.SignUpAsync();
        await _browser.AssertLoggedOutAsync();

        var answer = await _browser.LogInAsync(prefix + phone[1..]);

        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        await _browser.AssertLoggedInAsync(phone, "Customer");
    }

    [Fact(DisplayName = "T005-AC-02: a wrong password and an unknown phone number get the same answer, 401, and no session")]
    public async Task Refuses_a_wrong_password()
    {
        var phone = await _browser.SignUpAsync();

        var wrongPassword = await _browser.LogInAsync(phone, WrongPassword);
        var unknownPhone = await _browser.LogInAsync(Accounts.NewPhone());

        Assert.Equal(await BodyAsync(wrongPassword), await BodyAsync(unknownPhone));
        foreach (var answer in new[] { wrongPassword, unknownPhone })
        {
            await Problem.AssertAsync(answer, HttpStatusCode.Unauthorized, "wrong_credentials");
            Assert.False(answer.Headers.Contains("Set-Cookie"));
        }

        await _browser.AssertLoggedOutAsync();

        static async Task<string> BodyAsync(HttpResponseMessage answer)
        {
            await answer.Content.LoadIntoBufferAsync(Cancellation);
            var body = JsonNode.Parse(await answer.Content.ReadAsStringAsync(Cancellation))!.AsObject();
            body.Remove("traceId"); // Different for every request.
            return body.ToJsonString();
        }
    }

    [Theory(DisplayName = "TDR-018: a login with a missing field or a phone number in another form is rejected with 400, and the field is named")]
    [InlineData("phoneNumber", "01312345678", Password)]
    [InlineData("phoneNumber", null, Password)]
    [InlineData("password", "01012345678", null)]
    [InlineData("password", "01012345678", "")]
    public async Task Refuses_a_wrong_field(string field, string? phone, string? password)
    {
        var problem = await Problem.AssertAsync(await _browser.LogInAsync(phone, password), HttpStatusCode.BadRequest, "invalid_input");

        Assert.Equal([field], problem.GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }

    [Fact(DisplayName = "T005-AC-03: after 5 wrong passwords the right one is refused too, and after 15 minutes it works again")]
    public async Task Locks_after_5_wrong_passwords()
    {
        var phone = await _browser.SignUpAsync();
        var other = await _browser.SignUpAsync();
        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await Problem.AssertAsync(await _browser.LogInAsync(phone, WrongPassword), HttpStatusCode.Unauthorized, "wrong_credentials");
        }

        await Problem.AssertAsync(await _browser.LogInAsync(phone, WrongPassword), HttpStatusCode.Unauthorized, "account_locked");
        await AssertLockedAsync();

        // ASP.NET Core Identity compares the saved end of the lock with the real time, so the saved time is moved instead of the clock.
        await PassAsync(seconds: (15 * 60) - 30);
        await AssertLockedAsync();
        await PassAsync(seconds: 30);
        Assert.Equal(HttpStatusCode.NoContent, (await _browser.LogInAsync(phone)).StatusCode);
        await _browser.AssertLoggedInAsync(phone, "Customer");

        // Nobody else was locked.
        Assert.Equal(HttpStatusCode.NoContent, (await _browser.LogInAsync(other)).StatusCode);

        async Task AssertLockedAsync()
        {
            var refused = await _browser.LogInAsync(phone);
            await Problem.AssertAsync(refused, HttpStatusCode.Unauthorized, "account_locked");
            Assert.False(refused.Headers.Contains("Set-Cookie"));
            await _browser.AssertLoggedOutAsync();
        }

        Task PassAsync(int seconds) => app.Database.QueryAsync(
            $"UPDATE [identity].AspNetUsers SET LockoutEnd = DATEADD(second, -{seconds}, LockoutEnd) WHERE UserName = '{phone}'");
    }

    [Fact(DisplayName = "AU-10: 4 wrong passwords don't lock the account, and a right one starts the count again")]
    public async Task Right_password_starts_the_count_again()
    {
        var phone = await _browser.SignUpAsync();
        for (var round = 0; round < 2; round++)
        {
            for (var attempt = 1; attempt <= 4; attempt++)
            {
                await Problem.AssertAsync(await _browser.LogInAsync(phone, WrongPassword), HttpStatusCode.Unauthorized, "wrong_credentials");
            }

            Assert.Equal(HttpStatusCode.NoContent, (await _browser.LogInAsync(phone)).StatusCode);
        }
    }

    [Fact(DisplayName = "T005-AC-03: wrong passwords sent at the same moment are all counted, so nobody gets more than 5 guesses")]
    public async Task Counts_wrong_passwords_at_the_same_moment()
    {
        var phone = await _browser.SignUpAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => _browser.LogInAsync(phone, WrongPassword))));

        var codes = new List<string?>();
        foreach (var answer in answers)
        {
            codes.Add(JsonNode.Parse(await answer.Content.ReadAsStringAsync(Cancellation))?["code"]?.GetValue<string>());
        }

        Assert.Equal(4, codes.Count(code => code == "wrong_credentials"));
        Assert.Equal(16, codes.Count(code => code == "account_locked"));
        await Problem.AssertAsync(await _browser.LogInAsync(phone), HttpStatusCode.Unauthorized, "account_locked");
    }

    [Fact(DisplayName = "T005-AC-06: after logout, /api/me answers 401")]
    public async Task Logs_out()
    {
        var phone = await _browser.SignUpAsync();
        await _browser.LogInAsync(phone);
        await _browser.AssertLoggedInAsync(phone, "Customer");

        var answer = await _browser.PostAsync("/api/logout", null, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        await _browser.AssertLoggedOutAsync();
    }

    [Fact(DisplayName = "T005-AC-06: a logout ends the customer's sessions on every device, also for a copy of the cookie, and nobody else's")]
    public async Task Logout_ends_every_session()
    {
        var phone = await _browser.SignUpAsync();
        var other = await _browser.SignUpAsync();
        using var secondDevice = app.CreateBrowser();
        using var otherCustomer = app.CreateBrowser();
        var copiedCookie = (await _browser.LogInAsync(phone)).Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        await secondDevice.LogInAsync(phone);
        await otherCustomer.LogInAsync(other);
        using var copy = app.CreateClient();
        copy.DefaultRequestHeaders.Add("Cookie", copiedCookie);
        await secondDevice.AssertLoggedInAsync(phone, "Customer");
        await copy.AssertLoggedInAsync(phone, "Customer");

        Assert.Equal(HttpStatusCode.NoContent, (await _browser.PostAsync("/api/logout", null, Cancellation)).StatusCode);

        await _browser.AssertLoggedOutAsync();
        await secondDevice.AssertLoggedOutAsync();
        await copy.AssertLoggedOutAsync();
        await otherCustomer.AssertLoggedInAsync(other, "Customer");

        // The customer can log in again.
        Assert.Equal(HttpStatusCode.NoContent, (await _browser.LogInAsync(phone)).StatusCode);
        await _browser.AssertLoggedInAsync(phone, "Customer");
    }

    [Fact(DisplayName = "T005-AC-06: logouts and wrong passwords at the same moment don't disturb each other")]
    public async Task Logs_out_at_the_same_moment()
    {
        var phone = await _browser.SignUpAsync();
        var devices = Enumerable.Range(0, 6).Select(_ => app.CreateBrowser()).ToList();
        foreach (var device in devices)
        {
            await device.LogInAsync(phone);
        }

        var logouts = devices.Select(device => Task.Run(() => device.PostAsync("/api/logout", null, Cancellation))).ToList();
        var wrongPasswords = Enumerable.Range(0, 4).Select(_ => Task.Run(() => _browser.LogInAsync(phone, WrongPassword))).ToList();
        var answers = await Task.WhenAll(logouts);

        // The first logout ends the others' sessions too: they get 401, or 400 because their token belonged to the session.
        Assert.Contains(answers, answer => answer.StatusCode == HttpStatusCode.NoContent);
        Assert.DoesNotContain(answers, answer => answer.StatusCode >= HttpStatusCode.InternalServerError);
        Assert.All(await Task.WhenAll(wrongPasswords), answer => Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode));
        foreach (var device in devices)
        {
            await device.AssertLoggedOutAsync();
            device.Dispose();
        }

        // All 4 wrong passwords were counted: the next one locks the account.
        await Problem.AssertAsync(await _browser.LogInAsync(phone, WrongPassword), HttpStatusCode.Unauthorized, "account_locked");
    }

    [Theory(DisplayName = "T005-AC-07: a session ends after 8 hours without use, and every use starts the 8 hours again")]
    [InlineData(true, 7 * 60)]
    [InlineData(true, (8 * 60) - 1)]
    [InlineData(false, 8 * 60)]
    [InlineData(true, 7 * 60, 7 * 60, 7 * 60)]
    [InlineData(true, 20, (7 * 60) + 50)]
    [InlineData(true, 3 * 60, 7 * 60)]
    [InlineData(false, 3 * 60, 8 * 60)]
    public async Task Ends_after_8_hours_without_use(bool stillLoggedIn, params int[] minutesBetweenUses)
    {
        var phone = await _browser.SignUpAsync();
        await _browser.LogInAsync(phone);
        foreach (var minutes in minutesBetweenUses[..^1])
        {
            app.Clock.Move(TimeSpan.FromMinutes(minutes));
            await _browser.AssertLoggedInAsync(phone, "Customer");
        }

        app.Clock.Move(TimeSpan.FromMinutes(minutesBetweenUses[^1]));

        await (stillLoggedIn ? _browser.AssertLoggedInAsync(phone, "Customer") : _browser.AssertLoggedOutAsync());
    }

    [Fact(DisplayName = "T005-AC-08: JavaScript can't read the session cookie, it is only sent over HTTPS, and closing the browser deletes it")]
    public async Task Session_cookie_is_protected()
    {
        var login = await _browser.LogInAsync(await _browser.SignUpAsync());
        var renewed = await _browser.GetAsync("/api/me", Cancellation);

        foreach (var answer in new[] { login, renewed })
        {
            var cookie = Assert.Single(answer.Headers.GetValues("Set-Cookie"));
            Assert.StartsWith(SessionCookie + "=", cookie);
            var attributes = cookie.Split("; ")[1..].Select(attribute => attribute.Split('=')[0].ToLowerInvariant()).ToList();
            Assert.Contains("httponly", attributes);
            Assert.Contains("secure", attributes);
            Assert.DoesNotContain("expires", attributes);
            Assert.DoesNotContain("max-age", attributes);
        }
    }

    [Fact(DisplayName = "TDR-013: a login and a logout never write the password or the national ID number to the log")]
    public async Task Secrets_are_never_logged()
    {
        const string wrong = "my-wrong-password";
        var phone = await _browser.SignUpAsync();
        using var logs = new RecordedLogs();
        await using var recorded = new WalletApp(app.Database.ConnectionString, logs);
        using var browser = recorded.CreateBrowser();

        await browser.LogInAsync(phone, wrong);
        await browser.LogInAsync("wrong", wrong);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsync(phone)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await browser.PostAsync("/api/logout", null, Cancellation)).StatusCode);

        Assert.NotEmpty(logs.Lines);
        Assert.All([wrong, Password, Accounts.NationalIdOf(phone)], secret =>
            Assert.DoesNotContain(logs.Lines, line => line.Contains(secret)));
    }
}
