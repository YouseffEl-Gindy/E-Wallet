using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EWallet.Ledger.Contracts;
using EWallet.Shared;
using EWallet.Wallets.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

public sealed class TransferTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const string Address = "/api/transfers";

    private const string EverythingSaved = """
        SELECT CONCAT('transaction ', Id, ' ', WalletId, ' ', Status) FROM transactions.Transactions
        UNION ALL SELECT CONCAT('account ', Id, ' ', Balance, ' ', HeldAmount) FROM ledger.Accounts
        UNION ALL SELECT CONCAT('entry ', Id, ' ', TransactionId) FROM ledger.JournalEntries
        UNION ALL SELECT CONCAT('line ', Id, ' ', AccountId, ' ', Side, ' ', AmountMinor) FROM ledger.EntryLines
        ORDER BY 1
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "T007-AC-01: a transfer moves exactly the amount at once, and the ledger total and the bank account don't change")]
    [InlineData("0")]
    [InlineData("+20")]
    [InlineData("0020")]
    public async Task Moves_the_money(string prefix)
    {
        using var sender = await CreateCustomerAsync(10005);
        using var recipient = await CreateCustomerAsync(500);
        var bank = await GetBankBalanceAsync();
        var key = Guid.NewGuid();

        var answer = await sender.SendAsync(prefix + recipient.Phone[1..], 3005, key.ToString());

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var id = body.GetProperty("transactionId").GetGuid();
        Assert.Equal("Completed", body.GetProperty("status").GetString());
        Assert.Equal(new AccountBalance(7000, 0), await GetBalanceAsync(sender));
        Assert.Equal(new AccountBalance(3505, 0), await GetBalanceAsync(recipient));
        Assert.Equal(bank, await GetBankBalanceAsync());
        await AssertLedgerIsRightAsync();

        // 3 = transfer, 2 = Completed.
        Assert.Equal(
            [$"{sender.Wallet.Id} {recipient.Wallet.Id} 3 3005 2 {key} 1"],
            await app.Database.QueryAsync($"""
                SELECT CONCAT(WalletId, ' ', RecipientWalletId, ' ', Type, ' ', AmountMinor, ' ', Status, ' ', LOWER(IdempotencyKey), ' ',
                    IIF(CreatedAt = FinishedAt, 1, 0)) FROM transactions.Transactions WHERE Id = '{id}'
                """));
        Assert.Equal(
            [$"{sender.Wallet.LedgerAccountId} 1 3005", $"{recipient.Wallet.LedgerAccountId} 2 3005"],
            await app.Database.QueryAsync($"""
                SELECT CONCAT(l.AccountId, ' ', l.Side, ' ', l.AmountMinor) FROM ledger.EntryLines l
                JOIN ledger.JournalEntries e ON e.Id = l.JournalEntryId WHERE e.TransactionId = '{id}' ORDER BY l.Side
                """));
    }

    [Fact(DisplayName = "T007-AC-02: the whole available balance can be sent, and one piaster more is rejected with 422")]
    public async Task Refuses_more_than_the_balance()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();

        await AssertRefusedAsync(HttpStatusCode.UnprocessableEntity, "insufficient_funds", () => sender.SendAsync(recipient.Phone, 10001));

        await AssertSentAsync(sender.SendAsync(recipient.Phone, 10000));
        Assert.Equal(new AccountBalance(0, 0), await GetBalanceAsync(sender));
    }

    [Theory(DisplayName = "T007-AC-03: a transfer to the sender's own number is rejected with 422 in every accepted form")]
    [InlineData("0")]
    [InlineData("+20")]
    [InlineData("0020")]
    public async Task Refuses_the_own_number(string prefix)
    {
        using var sender = await CreateCustomerAsync(10000);

        await AssertRefusedAsync(
            HttpStatusCode.UnprocessableEntity, "transfer_to_self", () => sender.SendAsync(prefix + sender.Phone[1..], 1000));
    }

    [Fact(DisplayName = "T007-AC-04: a transfer to a number without a wallet is rejected with 404")]
    public async Task Refuses_a_number_without_a_wallet()
    {
        using var sender = await CreateCustomerAsync(10000);

        await AssertRefusedAsync(HttpStatusCode.NotFound, "wallet_not_found", () => sender.SendAsync(Accounts.NewPhone(), 1000));
    }

    [Fact(DisplayName = "T007-AC-05: with 100 EGP and a hold of 70 EGP, 31 EGP is rejected and 30 EGP works")]
    public async Task Held_money_cant_be_sent()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();
        await InUnitAsync(ledger => ledger.PlaceHoldAsync(Guid.NewGuid(), sender.Wallet.LedgerAccountId, 7000, Cancellation));

        await AssertRefusedAsync(HttpStatusCode.UnprocessableEntity, "insufficient_funds", () => sender.SendAsync(recipient.Phone, 3100));

        await AssertSentAsync(sender.SendAsync(recipient.Phone, 3000));
        Assert.Equal(new AccountBalance(7000, 7000), await GetBalanceAsync(sender));
    }

    [Fact(DisplayName = "T007-AC-06: a repeated key gets 409 with the first transaction's ID and status, whatever else is in the request")]
    public async Task Refuses_a_repeated_key()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();
        var key = Guid.NewGuid();
        var id = await AssertSentAsync(sender.SendAsync(recipient.Phone, 6000, key.ToString()));

        // The same request, the key in capitals, and requests that are also wrong in another way: the key is checked first.
        (string? Phone, long? Amount, string Key)[] repeated =
        [
            (recipient.Phone, 6000, key.ToString()),
            (recipient.Phone, 100, key.ToString().ToUpperInvariant()),
            (Accounts.NewPhone(), 6000, key.ToString()),
            (null, null, key.ToString()),
        ];
        foreach (var (phone, amount, sameKey) in repeated)
        {
            AssertIsFirst(id, await AssertRefusedAsync(
                HttpStatusCode.Conflict, "idempotency_key_used", () => sender.SendAsync(phone, amount, sameKey)));
        }

        Assert.Equal(new AccountBalance(4000, 0), await GetBalanceAsync(sender));
    }

    [Fact(DisplayName = "T007-AC-06: the same request at the same moment moves the money once, and the others get 409")]
    public async Task Moves_the_money_once()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();
        for (var round = 1; round <= 2; round++)
        {
            var key = Guid.NewGuid().ToString();

            // None of them finds the key when it looks, and then all of them want to save it.
            var answers = await AtTheSameMomentAsync(
                "transactions.Transactions", [.. Enumerable.Repeat(() => sender.SendAsync(recipient.Phone, 5000, key), 4)]);

            var id = await AssertSentAsync(Task.FromResult(Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK)));
            foreach (var repeated in answers.Where(answer => answer.StatusCode != HttpStatusCode.OK))
            {
                AssertIsFirst(id, await Problem.AssertAsync(repeated, HttpStatusCode.Conflict, "idempotency_key_used"));
            }

            // In the last round the first request takes all the money, and the others still hear about the key.
            Assert.Equal(new AccountBalance(10000 - (round * 5000), 0), await GetBalanceAsync(sender));
        }

        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "TDR-006: two customers can use the same key, because it is unique per wallet")]
    public async Task Key_is_unique_per_wallet()
    {
        using var first = await CreateCustomerAsync(1000);
        using var second = await CreateCustomerAsync(1000);
        var key = Guid.NewGuid().ToString();

        await AssertSentAsync(first.SendAsync(second.Phone, 1000, key));
        await AssertSentAsync(second.SendAsync(first.Phone, 1000, key));
    }

    [Fact(DisplayName = "T007-AC-07: the key of a rejected transfer can be used again")]
    public async Task Rejected_key_can_be_used_again()
    {
        using var sender = await CreateCustomerAsync(1000);
        using var recipient = await CreateCustomerAsync();
        var key = Guid.NewGuid().ToString();
        await Problem.AssertAsync(await sender.SendAsync(recipient.Phone, 1001, key), HttpStatusCode.UnprocessableEntity, "insufficient_funds");
        await Problem.AssertAsync(await sender.SendAsync(Accounts.NewPhone(), 1000, key), HttpStatusCode.NotFound, "wallet_not_found");
        await Problem.AssertAsync(await sender.SendAsync(recipient.Phone, 99, key), HttpStatusCode.BadRequest, "invalid_input");

        await AssertSentAsync(sender.SendAsync(recipient.Phone, 1000, key));
    }

    [Theory(DisplayName = "T007-AC-08: 1.00 and 50,000.00 EGP are accepted, and anything outside is rejected with 400")]
    [InlineData(100, true)]
    [InlineData(5_000_000, true)]
    [InlineData(99, false)]
    [InlineData(5_000_001, false)]
    [InlineData(0, false)]
    [InlineData(-100, false)]
    [InlineData(null, false)]
    public async Task Amount_limits(int? amountMinor, bool accepted)
    {
        using var sender = await CreateCustomerAsync(6_000_000);
        using var recipient = await CreateCustomerAsync(1000);
        if (accepted)
        {
            await AssertSentAsync(sender.SendAsync(recipient.Phone, amountMinor));
            return;
        }

        var problem = await AssertRefusedAsync(HttpStatusCode.BadRequest, "invalid_input", () => sender.SendAsync(recipient.Phone, amountMinor));
        Assert.Equal(["amountMinor"], FieldsOf(problem));
    }

    [Theory(DisplayName = "T007-AC-09: without an Idempotency-Key, or with one that isn't a GUID, the transfer is rejected with 400")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("order-1")]
    [InlineData("3f2b8c1e-5d47-4a90-b1c6-0e9a7d52f81")]
    public async Task Refuses_a_missing_key(string? key)
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();

        var problem = await AssertRefusedAsync(
            HttpStatusCode.BadRequest, "invalid_input", () => sender.PostAsync(JsonSerializer.Serialize(new { phoneNumber = recipient.Phone, amountMinor = 1000 }), key));

        Assert.Equal(["Idempotency-Key"], FieldsOf(problem));
    }

    [Fact(DisplayName = "PRD-004 §3: the recipient is checked before the amount, and two wrong fields are named at once")]
    public async Task Checks_in_the_agreed_order()
    {
        using var sender = await CreateCustomerAsync(10000);

        await AssertRefusedAsync(HttpStatusCode.NotFound, "wallet_not_found", () => sender.SendAsync(Accounts.NewPhone(), 1));
        await AssertRefusedAsync(HttpStatusCode.UnprocessableEntity, "transfer_to_self", () => sender.SendAsync(sender.Phone, 1));
        var problem = await AssertRefusedAsync(HttpStatusCode.BadRequest, "invalid_input", () => sender.SendAsync("01312345678", 1));
        Assert.Equal(["amountMinor", "phoneNumber"], FieldsOf(problem));
    }

    [Theory(DisplayName = "TDR-004: an amount that isn't a whole number of minor units is rejected with 400")]
    [InlineData("100.5")]
    [InlineData("1e400")]
    [InlineData("99999999999999999999")]
    [InlineData("\"many\"")]
    public async Task Refuses_a_fraction(string amount)
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();

        await AssertRefusedAsync(HttpStatusCode.BadRequest, "bad_request", () =>
            sender.PostAsync($$"""{"phoneNumber": "{{recipient.Phone}}", "amountMinor": {{amount}}}""", Guid.NewGuid().ToString()));
    }

    [Fact(DisplayName = "T007-AC-10: transfers at the same moment never spend more than the available balance")]
    public async Task Never_spends_the_same_money_twice()
    {
        using var first = await CreateCustomerAsync();
        using var second = await CreateCustomerAsync();
        using var sender = await CreateCustomerAsync(10000);

        var answers = await AtTheSameMomentAsync(
            "ledger.Accounts",
            () => sender.SendAsync(first.Phone, 4000), () => sender.SendAsync(second.Phone, 4000),
            () => sender.SendAsync(first.Phone, 4000), () => sender.SendAsync(second.Phone, 4000));

        Assert.Equal(2, answers.Count(answer => answer.StatusCode == HttpStatusCode.OK));
        foreach (var refused in answers.Where(answer => answer.StatusCode != HttpStatusCode.OK))
        {
            await Problem.AssertAsync(refused, HttpStatusCode.UnprocessableEntity, "insufficient_funds");
        }

        Assert.Equal(new AccountBalance(2000, 0), await GetBalanceAsync(sender));
        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "TDR-006: transfers in both directions at the same moment all work")]
    public async Task Works_in_both_directions()
    {
        using var first = await CreateCustomerAsync(10000);
        using var second = await CreateCustomerAsync(10000);

        var answers = await AtTheSameMomentAsync("ledger.Accounts", [.. Enumerable.Range(0, 20).Select<int, Func<Task<HttpResponseMessage>>>(
            number => number % 2 == 0 ? () => first.SendAsync(second.Phone, 300) : () => second.SendAsync(first.Phone, 200))]);

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Equal(new AccountBalance(9000, 0), await GetBalanceAsync(first));
        Assert.Equal(new AccountBalance(11000, 0), await GetBalanceAsync(second));
        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T007-AC-11: a branch and an admin get 403, and someone who isn't logged in gets 401")]
    public async Task Only_for_customers()
    {
        using var recipient = await CreateCustomerAsync();
        var (branch, _) = await app.CreateBranchAsync();
        using var admin = await app.CreateAdminAsync();
        using var nobody = app.CreateBrowser();

        await AssertRefusedAsync(HttpStatusCode.Forbidden, "forbidden", () => SendAsync(branch, recipient.Phone, 1000));
        await AssertRefusedAsync(HttpStatusCode.Forbidden, "forbidden", () => SendAsync(admin, recipient.Phone, 1000));
        await AssertRefusedAsync(HttpStatusCode.Unauthorized, "unauthorized", () => SendAsync(nobody, recipient.Phone, 1000));
        branch.Dispose();
    }

    [Fact(DisplayName = "T007-AC-12: when saving fails in the middle, neither wallet changes, nothing is saved, and the key can be used again")]
    public async Task Failure_in_the_middle_saves_nothing()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();
        var key = Guid.NewGuid().ToString();
        // The journal entry is saved last, after the transaction and both balances.
        await app.Database.QueryAsync("ALTER TABLE ledger.EntryLines WITH NOCHECK ADD CONSTRAINT Refuse_this CHECK (AmountMinor <> 1234)");
        try
        {
            await AssertRefusedAsync(
                HttpStatusCode.InternalServerError, "internal_server_error", () => sender.SendAsync(recipient.Phone, 1234, key));
        }
        finally
        {
            await app.Database.QueryAsync("ALTER TABLE ledger.EntryLines DROP CONSTRAINT Refuse_this");
        }

        await AssertSentAsync(sender.SendAsync(recipient.Phone, 1234, key));
    }

    [Fact(DisplayName = "T007-AC-01: when the connection breaks just after the commit, the customer still hears that the money was sent")]
    public async Task Lost_answer_after_saving()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();
        var key = Guid.NewGuid().ToString();
        app.LostCommit.AfterSaving = true;

        var id = await AssertSentAsync(sender.SendAsync(recipient.Phone, 1000, key));

        Assert.False(app.LostCommit.AfterSaving, "The connection wasn't broken.");
        Assert.Equal(new AccountBalance(9000, 0), await GetBalanceAsync(sender));
        Assert.Equal(new AccountBalance(1000, 0), await GetBalanceAsync(recipient));
        AssertIsFirst(id, await AssertRefusedAsync(
            HttpStatusCode.Conflict, "idempotency_key_used", () => sender.SendAsync(recipient.Phone, 1000, key)));
        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T007-AC-12: when the connection breaks just before the commit, nothing is saved, and the same key works")]
    public async Task Lost_connection_before_saving()
    {
        using var sender = await CreateCustomerAsync(10000);
        using var recipient = await CreateCustomerAsync();
        var key = Guid.NewGuid().ToString();
        app.LostCommit.BeforeSaving = true;

        await AssertRefusedAsync(
            HttpStatusCode.InternalServerError, "internal_server_error", () => sender.SendAsync(recipient.Phone, 1000, key));

        Assert.False(app.LostCommit.BeforeSaving, "The connection wasn't broken.");
        await AssertSentAsync(sender.SendAsync(recipient.Phone, 1000, key));
        Assert.Equal(new AccountBalance(9000, 0), await GetBalanceAsync(sender));
        await AssertLedgerIsRightAsync();
    }

    [Theory(DisplayName = "TDR-006: the database itself refuses a repeated key and a transaction that can't be right")]
    [InlineData("IdempotencyKey = (SELECT IdempotencyKey FROM transactions.Transactions WHERE Id = '{0}')", "IX_Transactions_WalletId_IdempotencyKey")]
    [InlineData("AmountMinor = 0", "CK_Transactions_AmountMinor")]
    [InlineData("Status = 4", "CK_Transactions_Status")]
    [InlineData("Type = 4, RecipientWalletId = NULL", "CK_Transactions_Type")]
    [InlineData("RecipientWalletId = NULL", "CK_Transactions_RecipientWalletId")]
    [InlineData("RecipientWalletId = WalletId", "CK_Transactions_RecipientWalletId")]
    [InlineData("Type = 1", "CK_Transactions_RecipientWalletId")]
    public async Task Database_refuses_wrong_values(string change, string constraint)
    {
        using var sender = await CreateCustomerAsync(1000);
        using var recipient = await CreateCustomerAsync();
        var first = await AssertSentAsync(sender.SendAsync(recipient.Phone, 100));
        var second = await AssertSentAsync(sender.SendAsync(recipient.Phone, 100));

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            app.Database.QueryAsync($"UPDATE transactions.Transactions SET {change.Replace("{0}", first.ToString())} WHERE Id = '{second}'"));

        Assert.Contains(constraint, error.Message);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient browser, string? phoneNumber, long? amountMinor, string? key = null) =>
        PostAsync(browser, JsonSerializer.Serialize(new { phoneNumber, amountMinor }), key ?? Guid.NewGuid().ToString());

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string body, string? key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Address) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        return await browser.SendAsync(request, Cancellation);
    }

    private static async Task<Guid> AssertSentAsync(Task<HttpResponseMessage> send)
    {
        var answer = await send;
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("transactionId").GetGuid();
    }

    private static void AssertIsFirst(Guid id, JsonElement problem)
    {
        Assert.Equal(id, problem.GetProperty("transactionId").GetGuid());
        Assert.Equal("Completed", problem.GetProperty("transactionStatus").GetString());
    }

    private static IEnumerable<string> FieldsOf(JsonElement problem) =>
        problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Order();

    private async Task<JsonElement> AssertRefusedAsync(HttpStatusCode status, string code, Func<Task<HttpResponseMessage>> send)
    {
        var before = await app.Database.QueryAsync(EverythingSaved);

        var problem = await Problem.AssertAsync(await send(), status, code);

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
        return problem;
    }

    /// <summary>
    /// Requests that only start together still run one after another by chance. So the table is locked for changes until the
    /// database says that every request waits for it. Then all of them go on at once.
    /// </summary>
    private async Task<HttpResponseMessage[]> AtTheSameMomentAsync(string table, params Func<Task<HttpResponseMessage>>[] requests)
    {
        await using var connection = new SqlConnection(app.Database.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(Cancellation);
        await using (var readLock = new SqlCommand($"SELECT COUNT(*) FROM {table} WITH (TABLOCK, HOLDLOCK)", connection, transaction))
        {
            await readLock.ExecuteScalarAsync(Cancellation);
        }

        var running = requests.Select(Task.Run).ToList();
        for (var attempt = 0; await CountWaitingAsync() < requests.Length; attempt++)
        {
            Assert.True(attempt < 200, "The requests didn't all reach the locked table.");
            await Task.Delay(50, Cancellation);
        }

        await transaction.RollbackAsync(Cancellation);
        return await Task.WhenAll(running);

        async Task<int> CountWaitingAsync() => int.Parse(Assert.Single(await app.Database.QueryAsync("""
            SELECT COUNT(DISTINCT request_session_id) FROM sys.dm_tran_locks
            WHERE request_status = 'WAIT' AND resource_database_id = DB_ID()
            """)));
    }

    private async Task<CustomerWithMoney> CreateCustomerAsync(long amountMinor = 0)
    {
        var (browser, phone) = await app.CreateCustomerAsync();
        await using var scope = app.CreateScope();
        var wallet = await scope.ServiceProvider.GetRequiredService<IWallets>().FindAsync(phone, Cancellation);
        if (amountMinor > 0)
        {
            await InUnitAsync(ledger => ledger.PostAsync(
                Guid.NewGuid(),
                [new(ILedger.CompanyBankAccountId, EntrySide.Debit, amountMinor), new(wallet!.LedgerAccountId, EntrySide.Credit, amountMinor)],
                Cancellation));
        }

        return new(browser, phone, wallet!);
    }

    private async Task InUnitAsync(Func<ILedger, Task> work)
    {
        await using var scope = app.CreateScope();
        await scope.ServiceProvider.GetRequiredService<UnitOfWork>()
            .ExecuteAsync(() => work(scope.ServiceProvider.GetRequiredService<ILedger>()), Cancellation);
    }

    private Task<AccountBalance> GetBalanceAsync(CustomerWithMoney customer) => GetBalanceAsync(customer.Wallet.LedgerAccountId);

    private Task<AccountBalance> GetBankBalanceAsync() => GetBalanceAsync(ILedger.CompanyBankAccountId);

    private async Task<AccountBalance> GetBalanceAsync(long account)
    {
        await using var scope = app.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ILedger>().GetBalanceAsync(account, Cancellation);
    }

    /// <summary>Debits = credits, every balance is the sum of its lines, and the company owes what it has (AC-GEN-06).</summary>
    private async Task AssertLedgerIsRightAsync() => Assert.Equal(["0", "0", "0"], await app.Database.QueryAsync("""
        SELECT SUM(IIF(Side = 1, AmountMinor, -AmountMinor)) FROM ledger.EntryLines
        UNION ALL SELECT SUM(IIF(Kind = 1, Balance, -Balance)) FROM ledger.Accounts
        UNION ALL SELECT COUNT(*) FROM (
            SELECT a.Id FROM ledger.Accounts a LEFT JOIN ledger.EntryLines l ON l.AccountId = a.Id GROUP BY a.Id, a.Balance
            HAVING a.Balance <> ISNULL(SUM(IIF(l.Side = a.Kind, l.AmountMinor, -l.AmountMinor)), 0)) wrong
        """));

    private sealed record CustomerWithMoney(HttpClient Browser, string Phone, WalletInfo Wallet) : IDisposable
    {
        public Task<HttpResponseMessage> SendAsync(string? phoneNumber, long? amountMinor, string? key = null) =>
            TransferTests.SendAsync(Browser, phoneNumber, amountMinor, key);

        public Task<HttpResponseMessage> PostAsync(string body, string? key) => TransferTests.PostAsync(Browser, body, key);

        public void Dispose() => Browser.Dispose();
    }
}
