using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace EWallet.Integration.Tests;

public sealed class StaffTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Lookup = "/api/branch/customer-lookup";

    private const string UsersAndBranches = """
        SELECT CONCAT('user ', Id, ' ', UserName) FROM [identity].AspNetUsers
        UNION ALL SELECT CONCAT('role ', UserId, ' ', RoleId) FROM [identity].AspNetUserRoles
        UNION ALL SELECT CONCAT('branch ', Id, ' ', IsDisabled) FROM [identity].Branches
        ORDER BY 1
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "T006-AC-03: an admin adds a branch, sees it in the list, and the branch logs in on the staff login")]
    public async Task Adds_a_branch()
    {
        using var admin = await app.CreateAdminAsync();
        var code = Accounts.NewCode();

        var answer = await admin.AddBranchAsync(code);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal($$"""{"code":"{{code}}","isDisabled":false}""", await answer.Content.ReadAsStringAsync(Cancellation));
        Assert.Contains((code, false), await ListAsync(admin));
        using var browser = app.CreateBrowser();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsStaffAsync(code)).StatusCode);
        await browser.AssertLoggedInAsync(code, "Branch");
    }

    [Theory(DisplayName = "T006-AC-04: a wrong branch code or password is rejected with 400 and named, and nothing is saved")]
    [InlineData("code", "ab", Accounts.Password)]
    [InlineData("code", "abcdefghijklmnopqrstu", Accounts.Password)]
    [InlineData("code", "12345", Accounts.Password)]
    [InlineData("code", "cairo 1", Accounts.Password)]
    [InlineData("code", null, Accounts.Password)]
    [InlineData("password", "cairo-1", "7-chars")]
    [InlineData("password", "cairo-1", "        ")]
    [InlineData("password", "cairo-1", null)]
    public async Task Refuses_a_wrong_field(string field, string? code, string? password)
    {
        using var admin = await app.CreateAdminAsync();
        var before = await app.Database.QueryAsync(UsersAndBranches);

        var problem = await Problem.AssertAsync(await admin.AddBranchAsync(code, password), HttpStatusCode.BadRequest, "invalid_input");

        Assert.Equal([field], problem.GetProperty("errors").EnumerateObject().Select(error => error.Name));
        Assert.Equal(before, await app.Database.QueryAsync(UsersAndBranches));
    }

    [Fact(DisplayName = "T006-AC-04: a code already used is rejected with 409, also in capitals or as the admin's name, and nothing is saved")]
    public async Task Refuses_a_used_code()
    {
        using var admin = await app.CreateAdminAsync();
        var code = Accounts.NewCode();
        await admin.AddBranchAsync(code);
        var before = await app.Database.QueryAsync(UsersAndBranches);

        foreach (var used in new[] { code, code.ToUpperInvariant(), WalletApp.AdminName })
        {
            await Problem.AssertAsync(await admin.AddBranchAsync(used), HttpStatusCode.Conflict, "branch_code_used");
        }

        Assert.Equal(before, await app.Database.QueryAsync(UsersAndBranches));
    }

    [Fact(DisplayName = "T006-AC-04: the same code added at the same moment creates one branch")]
    public async Task One_branch_at_the_same_moment()
    {
        using var admin = await app.CreateAdminAsync();
        var code = Accounts.NewCode();

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => admin.AddBranchAsync(code))));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.OK))
        {
            await Problem.AssertAsync(refused, HttpStatusCode.Conflict, "branch_code_used");
        }

        Assert.Single(await ListAsync(admin), branch => branch.Code == code);
    }

    [Fact(DisplayName = "TDR-012: when the branch can't be saved, its login isn't saved either")]
    public async Task Failed_branch_leaves_nothing_behind()
    {
        using var admin = await app.CreateAdminAsync();
        var before = await app.Database.QueryAsync(UsersAndBranches);
        await app.Database.QueryAsync("ALTER TABLE [identity].Branches WITH NOCHECK ADD CONSTRAINT Refuse_all CHECK (Id < 0)");
        try
        {
            await Problem.AssertAsync(
                await admin.AddBranchAsync(Accounts.NewCode()), HttpStatusCode.InternalServerError, "internal_server_error");
        }
        finally
        {
            await app.Database.QueryAsync("ALTER TABLE [identity].Branches DROP CONSTRAINT Refuse_all");
        }

        Assert.Equal(before, await app.Database.QueryAsync(UsersAndBranches));
    }

    [Fact(DisplayName = "TDR-013: the database refuses a branch without a login")]
    public async Task Database_refuses_a_branch_without_a_user()
    {
        var error = await Assert.ThrowsAsync<SqlException>(() =>
            app.Database.QueryAsync("INSERT [identity].Branches (Id, IsDisabled) VALUES (-1, 0)"));

        Assert.Contains("FK_Branches_AspNetUsers_Id", error.Message);
    }

    [Fact(DisplayName = "T006-AC-05: a disabled branch can't log in, and its open sessions stop working on their next request")]
    public async Task Disables_a_branch()
    {
        var (branch, code) = await app.CreateBranchAsync();
        var (other, otherCode) = await app.CreateBranchAsync();
        using var secondComputer = app.CreateBrowser();
        await secondComputer.LogInAsStaffAsync(code);
        using var admin = await app.CreateAdminAsync();

        // In capitals, because a code is the same in every spelling.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DisableBranchAsync(code.ToUpperInvariant())).StatusCode);

        await branch.AssertLoggedOutAsync();
        await secondComputer.AssertLoggedOutAsync();
        var login = await branch.LogInAsStaffAsync(code);
        await Problem.AssertAsync(login, HttpStatusCode.Unauthorized, "branch_disabled");
        Assert.False(login.Headers.Contains("Set-Cookie"));
        await branch.AssertLoggedOutAsync();
        await Problem.AssertAsync(await branch.LogInAsStaffAsync(code, "wrong-password"), HttpStatusCode.Unauthorized, "wrong_credentials");

        // Nobody else is affected, and disabling it again changes nothing.
        await other.AssertLoggedInAsync(otherCode, "Branch");
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DisableBranchAsync(code)).StatusCode);
        var branches = await ListAsync(admin);
        Assert.Contains((code, true), branches);
        Assert.Contains((otherCode, false), branches);
        branch.Dispose();
        other.Dispose();
    }

    [Fact(DisplayName = "TDR-018: disabling something that isn't a branch answers 404 and changes nothing")]
    public async Task Disables_only_branches()
    {
        var (customer, phone) = await app.CreateCustomerAsync();
        using var admin = await app.CreateAdminAsync();

        foreach (var code in new[] { "no-such-branch", phone, WalletApp.AdminName })
        {
            await Problem.AssertAsync(await admin.DisableBranchAsync(code), HttpStatusCode.NotFound, "not_found");
        }

        await customer.AssertLoggedInAsync(phone, "Customer");
        await admin.AssertLoggedInAsync(WalletApp.AdminName, "Admin");
        customer.Dispose();
    }

    [Fact(DisplayName = "T006-AC-06: a customer can't log in on the staff login, and trying doesn't lock the customer's account")]
    public async Task Customer_is_refused_on_the_staff_login()
    {
        using var browser = app.CreateBrowser();
        var phone = await browser.SignUpAsync();

        for (var attempt = 0; attempt < 6; attempt++)
        {
            await Problem.AssertAsync(await browser.LogInAsStaffAsync(phone), HttpStatusCode.Unauthorized, "wrong_credentials");
            await Problem.AssertAsync(await browser.LogInAsStaffAsync(phone, "wrong-password"), HttpStatusCode.Unauthorized, "wrong_credentials");
        }

        await browser.AssertLoggedOutAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsync(phone)).StatusCode);
    }

    [Fact(DisplayName = "T006-AC-06: a branch and the admin can't log in on the customer login")]
    public async Task Staff_is_refused_on_the_customer_login()
    {
        var (branch, code) = await app.CreateBranchAsync();
        branch.Dispose();
        using var browser = app.CreateBrowser();

        // They aren't phone numbers, so the customer login refuses them before it looks for an account.
        await Problem.AssertAsync(await browser.LogInAsync(code), HttpStatusCode.BadRequest, "invalid_input");
        await Problem.AssertAsync(await browser.LogInAsync(WalletApp.AdminName, WalletApp.AdminPassword), HttpStatusCode.BadRequest, "invalid_input");

        // Even if a branch had a phone number as its code.
        var phone = Accounts.NewPhone();
        await app.Database.QueryAsync($"UPDATE [identity].AspNetUsers SET UserName = '{phone}', NormalizedUserName = '{phone}' WHERE UserName = '{code}'");
        await Problem.AssertAsync(await browser.LogInAsync(phone), HttpStatusCode.Unauthorized, "wrong_credentials");
        await browser.AssertLoggedOutAsync();
    }

    [Fact(DisplayName = "TDR-018: a staff login with missing fields is rejected with 400, and an unknown name like a wrong password")]
    public async Task Refuses_a_wrong_staff_login()
    {
        using var browser = app.CreateBrowser();

        var problem = await Problem.AssertAsync(await browser.LogInAsStaffAsync(null, ""), HttpStatusCode.BadRequest, "invalid_input");
        Assert.Equal(["password", "userName"], problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Order());
        await Problem.AssertAsync(await browser.LogInAsStaffAsync("nobody"), HttpStatusCode.Unauthorized, "wrong_credentials");
    }

    [Theory(DisplayName = "TDR-018: a name that no account can have is answered like an unknown one, not with 500")]
    [InlineData("a\uFFFEb")]
    [InlineData("القاهرة")]
    [InlineData("a\0b")]
    public async Task Refuses_an_impossible_name(string name)
    {
        using var admin = await app.CreateAdminAsync();
        using var browser = app.CreateBrowser();

        await Problem.AssertAsync(await browser.LogInAsStaffAsync(name), HttpStatusCode.Unauthorized, "wrong_credentials");
        if (!name.Contains('\0')) // The web server itself refuses this one in an address.
        {
            await Problem.AssertAsync(await admin.DisableBranchAsync(Uri.EscapeDataString(name)), HttpStatusCode.NotFound, "not_found");
        }
    }

    [Fact(DisplayName = "AU-10: 5 wrong passwords lock a branch too, and a logout ends the sessions of all its computers")]
    public async Task Staff_follows_the_rules_of_customers()
    {
        var (first, code) = await app.CreateBranchAsync();
        using var second = app.CreateBrowser();
        await second.LogInAsStaffAsync(code);

        Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsync("/api/logout", null, Cancellation)).StatusCode);
        await first.AssertLoggedOutAsync();
        await second.AssertLoggedOutAsync();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await Problem.AssertAsync(await first.LogInAsStaffAsync(code, "wrong-password"), HttpStatusCode.Unauthorized, "wrong_credentials");
        }

        await Problem.AssertAsync(await first.LogInAsStaffAsync(code, "wrong-password"), HttpStatusCode.Unauthorized, "account_locked");
        await Problem.AssertAsync(await first.LogInAsStaffAsync(code), HttpStatusCode.Unauthorized, "account_locked");
        first.Dispose();
    }

    [Fact(DisplayName = "T006-AC-08: a branch gets the national ID number for a phone number in every form, and 404 for one without a wallet")]
    public async Task Looks_up_a_customer()
    {
        var (customer, phone) = await app.CreateCustomerAsync();
        customer.Dispose();
        var (branch, code) = await app.CreateBranchAsync();

        foreach (var prefix in new[] { "0", "+20", "0020" })
        {
            var answer = await LookupAsync(branch, prefix + phone[1..]);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Equal($$"""{"nationalId":"{{Accounts.NationalIdOf(phone)}}"}""", await answer.Content.ReadAsStringAsync(Cancellation));
            Assert.True(answer.Headers.CacheControl?.NoStore);
        }

        await Problem.AssertAsync(await LookupAsync(branch, Accounts.NewPhone()), HttpStatusCode.NotFound, "wallet_not_found");
        foreach (var wrong in new[] { "01312345678", code, "", null })
        {
            await Problem.AssertAsync(await LookupAsync(branch, wrong), HttpStatusCode.BadRequest, "invalid_input");
        }

        branch.Dispose();
    }

    [Fact(DisplayName = "T006-AC-09: a customer and an admin get 403 on the lookup, and the number and the passwords are never in the log")]
    public async Task National_id_is_only_for_branches()
    {
        var (customer, phone) = await app.CreateCustomerAsync();
        customer.Dispose();
        var (branch, code) = await app.CreateBranchAsync();
        branch.Dispose();
        using var logs = new RecordedLogs();
        await using var recorded = new WalletApp(app.Database.ConnectionString, logs);
        using var browser = recorded.CreateBrowser();

        await browser.LogInAsync(phone);
        await AssertForbiddenAsync();
        await browser.LogInAsStaffAsync(WalletApp.AdminName, WalletApp.AdminPassword);
        await AssertForbiddenAsync();
        const string newPassword = "password-of-a-new-branch";
        Assert.Equal(HttpStatusCode.OK, (await browser.AddBranchAsync(Accounts.NewCode(), newPassword)).StatusCode);
        await browser.LogInAsStaffAsync(code);
        Assert.Equal(HttpStatusCode.OK, (await LookupAsync(browser, phone)).StatusCode);

        Assert.NotEmpty(logs.Lines);
        Assert.All([Accounts.NationalIdOf(phone), Accounts.Password, WalletApp.AdminPassword, newPassword], secret =>
            Assert.DoesNotContain(logs.Lines, line => line.Contains(secret)));

        async Task AssertForbiddenAsync()
        {
            var answer = await LookupAsync(browser, phone);
            await Problem.AssertAsync(answer, HttpStatusCode.Forbidden, "forbidden");
            Assert.DoesNotContain(Accounts.NationalIdOf(phone), await answer.Content.ReadAsStringAsync(Cancellation));
        }
    }

    private static Task<HttpResponseMessage> LookupAsync(HttpClient browser, string? phoneNumber) =>
        browser.PostAsJsonAsync(Lookup, new { phoneNumber }, Cancellation);

    private static async Task<List<(string Code, bool IsDisabled)>> ListAsync(HttpClient admin) =>
        [.. (await admin.GetFromJsonAsync<JsonElement>("/api/branches", Cancellation)).EnumerateArray()
            .Select(branch => (branch.GetProperty("code").GetString()!, branch.GetProperty("isDisabled").GetBoolean()))];
}
