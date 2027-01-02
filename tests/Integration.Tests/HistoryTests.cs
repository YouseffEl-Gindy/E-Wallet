using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace EWallet.Integration.Tests;

public sealed class HistoryTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Address = "/api/transactions";

    private static readonly DateTimeOffset _start = new(2027, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "T008-AC-03: the sender and the recipient both see a transfer, each with the other's phone number and the right direction")]
    public async Task Both_sides_see_a_transfer()
    {
        using var sender = await app.CreateCustomerWithMoneyAsync(10000);
        using var recipient = await app.CreateCustomerWithMoneyAsync();
        var before = app.Clock.GetUtcNow();
        var id = await SendAsync(sender, recipient, 3005);
        var after = app.Clock.GetUtcNow();

        foreach (var (customer, direction, other) in new[] { (sender, "Sent", recipient), (recipient, "Received", sender) })
        {
            var one = await GetAsync(customer, $"{Address}/{id}");
            var list = await GetAsync(customer, Address);

            Assert.Equal(
                ["transactionId", "type", "amountMinor", "status", "failureReason", "direction", "otherPhoneNumber", "createdAt", "finishedAt"],
                one.EnumerateObject().Select(field => field.Name));
            Assert.Equal(id, one.GetProperty("transactionId").GetGuid());
            Assert.Equal("Transfer", one.GetProperty("type").GetString());
            Assert.Equal(3005, one.GetProperty("amountMinor").GetInt64());
            Assert.Equal("Completed", one.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, one.GetProperty("failureReason").ValueKind);
            Assert.Equal(direction, one.GetProperty("direction").GetString());
            Assert.Equal(other.Phone, one.GetProperty("otherPhoneNumber").GetString());
            Assert.InRange(one.GetProperty("createdAt").GetDateTimeOffset(), before, after);
            Assert.Equal(one.GetProperty("createdAt").GetDateTimeOffset(), one.GetProperty("finishedAt").GetDateTimeOffset());
            Assert.Equal(one.GetRawText(), Assert.Single(list.GetProperty("transactions").EnumerateArray()).GetRawText());
        }
    }

    // 1 = top-up, 2 = withdrawal. 1 = Pending, 2 = Completed, 3 = Failed.
    [Theory(DisplayName = "T008, How 2: a top-up and a withdrawal show their status, the reason if they Failed, and no other person")]
    [InlineData(1, 1, null, "TopUp", "Pending", null)]
    [InlineData(1, 2, null, "TopUp", "Completed", null)]
    [InlineData(2, 3, 1, "Withdrawal", "Failed", "DeclinedByBank")]
    [InlineData(2, 3, 2, "Withdrawal", "Failed", "BankUnreachable")]
    [InlineData(1, 3, 3, "TopUp", "Failed", "TechnicalError")]
    public async Task Shows_the_status_and_the_reason(
        int savedType, int savedStatus, int? savedReason, string type, string status, string? reason)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await SaveAsync(customer.Wallet.Id, null, _start, savedType, savedStatus, savedReason);

        var one = await GetAsync(customer, $"{Address}/{id}");

        Assert.Equal(type, one.GetProperty("type").GetString());
        Assert.Equal(status, one.GetProperty("status").GetString());
        Assert.Equal(reason, one.GetProperty("failureReason").GetString());
        Assert.Equal(JsonValueKind.Null, one.GetProperty("direction").ValueKind);
        Assert.Equal(JsonValueKind.Null, one.GetProperty("otherPhoneNumber").ValueKind);
        Assert.Equal(_start, one.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(savedStatus == 1 ? JsonValueKind.Null : JsonValueKind.String, one.GetProperty("finishedAt").ValueKind);
        Assert.Equal(one.GetRawText(), Assert.Single((await GetAsync(customer, Address)).GetProperty("transactions").EnumerateArray()).GetRawText());
    }

    [Fact(DisplayName = "T008-AC-02: someone else's transaction gets the same 404 as one that doesn't exist, and isn't in the list")]
    public async Task Hides_the_transactions_of_others()
    {
        using var sender = await app.CreateCustomerWithMoneyAsync(10000);
        using var recipient = await app.CreateCustomerWithMoneyAsync();
        using var other = await app.CreateCustomerWithMoneyAsync();
        var transfer = await SendAsync(sender, recipient, 1000);
        var topUp = await SaveAsync(sender.Wallet.Id, null, _start);
        var unknown = await ReadNotFoundAsync(other, $"{Address}/{Guid.NewGuid()}");

        Assert.Equal(unknown, await ReadNotFoundAsync(other, $"{Address}/{transfer}"));
        Assert.Equal(unknown, await ReadNotFoundAsync(other, $"{Address}/{topUp}"));
        Assert.Equal(unknown, await ReadNotFoundAsync(recipient, $"{Address}/{topUp}"));
        // The list can't be used to find out either.
        Assert.Equal(unknown, await ReadNotFoundAsync(other, $"{Address}?after={Guid.NewGuid()}"));
        Assert.Equal(unknown, await ReadNotFoundAsync(other, $"{Address}?after={transfer}"));
        Assert.Empty((await GetAsync(other, Address)).GetProperty("transactions").EnumerateArray());
    }

    [Theory(DisplayName = "TDR-018: an ID that isn't a GUID is rejected with 400")]
    [InlineData("/1")]
    [InlineData("?after=1")]
    public async Task Refuses_a_wrong_id(string wrong)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();

        await Problem.AssertAsync(await customer.Browser.GetAsync(Address + wrong, Cancellation), HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact(DisplayName = "T008-AC-04: 25 transactions come newest first, 20 and then 5, with none repeated or missing when a new one arrives in between")]
    public async Task Pages()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        using var other = await app.CreateCustomerWithMoneyAsync(1000);
        // Top-ups, sent and received transfers. Ten at a time have the same time, so the page ends between equal times.
        for (var number = 0; number < 25; number++)
        {
            var time = _start.AddMinutes(number / 10);
            _ = (number % 3) switch
            {
                0 => await SaveAsync(customer.Wallet.Id, null, time),
                1 => await SaveAsync(customer.Wallet.Id, other.Wallet.Id, time),
                _ => await SaveAsync(other.Wallet.Id, customer.Wallet.Id, time),
            };
        }

        var expected = await app.Database.QueryAsync($"""
            SELECT Id FROM transactions.Transactions WHERE {customer.Wallet.Id} IN (WalletId, RecipientWalletId) ORDER BY CreatedAt DESC, Id DESC
            """);
        Assert.Equal(25, expected.Count);

        var first = await GetAsync(customer, Address);
        await SendAsync(other, customer, 1000);
        var second = await GetAsync(customer, $"{Address}?after={first.GetProperty("next").GetGuid()}");

        Assert.Equal(expected[..20], IdsOf(first));
        Assert.Equal(expected[20..], IdsOf(second));
        Assert.Equal(JsonValueKind.Null, second.GetProperty("next").ValueKind);
    }

    [Theory(DisplayName = "T008-AC-04: there is a next page only when there are more than 20 transactions")]
    [InlineData(20)]
    [InlineData(21)]
    public async Task Next_page_only_if_there_is_more(int count)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        for (var number = 0; number < count; number++)
        {
            await SaveAsync(customer.Wallet.Id, null, _start.AddSeconds(number));
        }

        var page = await GetAsync(customer, Address);

        Assert.Equal(20, IdsOf(page).Count);
        Assert.Equal(count > 20 ? JsonValueKind.String : JsonValueKind.Null, page.GetProperty("next").ValueKind);
    }

    [Fact(DisplayName = "T008-AC-05: a customer without transactions gets an empty list")]
    public async Task Empty_list()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();

        Assert.Equal("""{"transactions":[],"next":null}""", (await GetAsync(customer, Address)).GetRawText());
    }

    [Fact(DisplayName = "T008-AC-06: no answer contains a national ID number, neither the customer's own nor the other person's")]
    public async Task Never_shows_a_national_id()
    {
        using var sender = await app.CreateCustomerWithMoneyAsync(10000);
        using var recipient = await app.CreateCustomerWithMoneyAsync();
        var id = await SendAsync(sender, recipient, 1000);

        foreach (var customer in new[] { sender, recipient })
        {
            foreach (var address in new[] { "/api/wallet", Address, $"{Address}/{id}" })
            {
                var answer = (await GetAsync(customer, address)).GetRawText();

                Assert.DoesNotContain(Accounts.NationalIdOf(sender.Phone), answer);
                Assert.DoesNotContain(Accounts.NationalIdOf(recipient.Phone), answer);
                Assert.DoesNotContain("national", answer, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact(DisplayName = "T008-AC-07: a branch gets 403 on the list, an admin on one transaction too, and someone who isn't logged in gets 401")]
    public async Task Only_for_customers()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await SaveAsync(customer.Wallet.Id, null, _start);
        var (branch, _) = await app.CreateBranchAsync();
        using var loggedInBranch = branch;
        using var admin = await app.CreateAdminAsync();
        using var nobody = app.CreateBrowser();

        foreach (var address in new[] { Address, $"{Address}/{id}" })
        {
            await Problem.AssertAsync(await admin.GetAsync(address, Cancellation), HttpStatusCode.Forbidden, "forbidden");
            await Problem.AssertAsync(await nobody.GetAsync(address, Cancellation), HttpStatusCode.Unauthorized, "unauthorized");
        }

        // One transaction is open to the branch that made it (T013-AC-12).
        await Problem.AssertAsync(await branch.GetAsync(Address, Cancellation), HttpStatusCode.Forbidden, "forbidden");
        await Problem.AssertAsync(await branch.GetAsync($"{Address}/{id}", Cancellation), HttpStatusCode.NotFound, "not_found");
    }

    private static async Task<JsonElement> GetAsync(CustomerWithMoney customer, string address)
    {
        var answer = await customer.Browser.GetAsync(address, Cancellation);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    /// <summary>The whole answer, except the ID that every request gets for the logs.</summary>
    private static async Task<string> ReadNotFoundAsync(CustomerWithMoney customer, string address)
    {
        var problem = await Problem.AssertAsync(await customer.Browser.GetAsync(address, Cancellation), HttpStatusCode.NotFound, "not_found");
        return string.Join(", ", problem.EnumerateObject().Where(field => field.Name != "traceId"));
    }

    private static List<string> IdsOf(JsonElement page) =>
        [.. page.GetProperty("transactions").EnumerateArray().Select(transaction => transaction.GetProperty("transactionId").GetString()!)];

    private static async Task<Guid> SendAsync(CustomerWithMoney sender, CustomerWithMoney recipient, long amountMinor)
    {
        var answer = await sender.SendAsync(recipient.Phone, amountMinor);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("transactionId").GetGuid();
    }

    /// <summary>Saves a transaction directly, with a time of our choice. With a recipient it is a transfer, otherwise branch 0 made it.</summary>
    private async Task<Guid> SaveAsync(
        long walletId, long? recipientWalletId, DateTimeOffset createdAt, int type = 1, int status = 2, int? failureReason = null)
    {
        var id = Guid.NewGuid();
        var time = createdAt.ToString("O", CultureInfo.InvariantCulture);
        await app.Database.QueryAsync($"""
            INSERT INTO transactions.Transactions
                (Id, WalletId, RecipientWalletId, Type, AmountMinor, Status, FailureReason, IdempotencyKey, CreatedAt, FinishedAt, BranchId)
            VALUES ('{id}', {walletId}, {recipientWalletId?.ToString(CultureInfo.InvariantCulture) ?? "NULL"}, {(recipientWalletId is null ? type : 3)},
                1000, {status}, {failureReason?.ToString(CultureInfo.InvariantCulture) ?? "NULL"}, NEWID(), '{time}', {(status == 1 ? "NULL" : $"'{time}'")},
                {(recipientWalletId is null ? "0" : "NULL")})
            """);
        return id;
    }
}
