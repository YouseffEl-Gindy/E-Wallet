using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EWallet.BankIntegration.Contracts;
using EWallet.Ledger.Contracts;
using EWallet.Shared;
using EWallet.Transactions.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

/// <summary>Nothing sends the requests to the bank here. The tests bring its result themselves.</summary>
public sealed class TopUpTests(RunningApp app) : IClassFixture<RunningApp>, IAsyncLifetime
{
    private HttpClient? _branch;
    private string _branchCode = "";
    private int _tries;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private HttpClient Branch => _branch ?? throw new InvalidOperationException("The branch isn't logged in.");

    public async ValueTask InitializeAsync() => (_branch, _branchCode) = await app.CreateBranchAsync();

    public ValueTask DisposeAsync()
    {
        _branch?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory(DisplayName = "T013-AC-01, AC-07: a top-up answers 202 Pending, and saves one transaction with its branch and one outbox message")]
    [InlineData("0")]
    [InlineData("+20")]
    [InlineData("0020")]
    public async Task Is_accepted(string prefix)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var key = Guid.NewGuid();
        var before = app.Clock.GetUtcNow();

        var answer = await Branch.TopUpAsync(prefix + customer.Phone[1..], 10005, key.ToString());

        Assert.Equal(HttpStatusCode.Accepted, answer.StatusCode);
        var body = await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal(["transactionId", "status"], body.EnumerateObject().Select(field => field.Name));
        Assert.Equal("Pending", body.GetProperty("status").GetString());
        var id = body.GetProperty("transactionId").GetGuid();

        // 1 = top-up, 1 = Pending.
        Assert.Equal(
            [$"{customer.Wallet.Id} - 1 10005 1 - {key} {await FindBranchIdAsync(_branchCode)} - -"],
            await app.Database.QueryAsync($"""
                SELECT CONCAT(WalletId, ' ', ISNULL(STR(RecipientWalletId), '-'), ' ', Type, ' ', AmountMinor, ' ', Status, ' ',
                    ISNULL(STR(FailureReason), '-'), ' ', LOWER(IdempotencyKey), ' ', BranchId, ' ', ISNULL(BankReference, '-'), ' ',
                    ISNULL(CONVERT(varchar, FinishedAt), '-'))
                FROM transactions.Transactions WHERE WalletId = {customer.Wallet.Id}
                """));
        // 1 = deposit, 1 = Pending. It is due at once, and nobody has tried it.
        Assert.Equal(
            [$"{id} 1 10005 1 0 due - -"],
            await app.Database.QueryAsync($"""
                SELECT CONCAT(LOWER(m.TransactionId), ' ', m.Type, ' ', m.AmountMinor, ' ', m.Status, ' ', m.Attempts, ' ',
                    IIF(m.NextAttemptAt = m.CreatedAt, 'due', 'later'), ' ', ISNULL(m.LastError, '-'), ' ', ISNULL(CONVERT(varchar, m.SentAt), '-'))
                FROM bank.OutboxMessages m JOIN transactions.Transactions t ON t.Id = m.TransactionId WHERE t.WalletId = {customer.Wallet.Id}
                """));

        var seen = await ReadAsync(Branch, id);
        Assert.Equal("TopUp", seen.GetProperty("type").GetString());
        Assert.Equal(10005, seen.GetProperty("amountMinor").GetInt64());
        Assert.Equal("Pending", seen.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, seen.GetProperty("finishedAt").ValueKind);
        Assert.InRange(seen.GetProperty("createdAt").GetDateTimeOffset(), before, app.Clock.GetUtcNow());
        // The customer sees the same operation.
        Assert.Equal(seen.GetRawText(), (await ReadAsync(customer.Browser, id)).GetRawText());
    }

    [Fact(DisplayName = "T013-AC-02: while the top-up is Pending, no balance changes, and the money can't be spent")]
    public async Task Pending_money_isnt_in_the_wallet()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync(1000);
        using var other = await app.CreateCustomerWithMoneyAsync();
        var bank = await app.GetBankBalanceAsync();

        await TopUpAsync(customer, 5000);

        Assert.Equal(new AccountBalance(1000, 0), await app.GetBalanceAsync(customer));
        Assert.Equal(bank, await app.GetBankBalanceAsync());
        await app.AssertRefusedAsync(HttpStatusCode.UnprocessableEntity, "insufficient_funds", () => customer.SendAsync(other.Phone, 1001));
        await app.AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T013-AC-03: Approved completes the top-up, and the wallet and the bank account get exactly the amount")]
    public async Task Approved()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync(500);
        using var other = await app.CreateCustomerWithMoneyAsync();
        var bank = await app.GetBankBalanceAsync();
        var id = await TopUpAsync(customer, 10005);

        Assert.Equal(BankResultOutcome.Applied, await ApplyAsync(id, BankResult.Approved, "BANK-7"));

        Assert.Equal(new AccountBalance(10505, 0), await app.GetBalanceAsync(customer));
        Assert.Equal(new AccountBalance(bank.BalanceMinor + 10005, 0), await app.GetBankBalanceAsync());
        // 1 = debit, 2 = credit.
        Assert.Equal(
            [$"{ILedger.CompanyBankAccountId} 1 10005", $"{customer.Wallet.LedgerAccountId} 2 10005"],
            await app.Database.QueryAsync($"""
                SELECT CONCAT(l.AccountId, ' ', l.Side, ' ', l.AmountMinor) FROM ledger.EntryLines l
                JOIN ledger.JournalEntries e ON e.Id = l.JournalEntryId WHERE e.TransactionId = '{id}' ORDER BY l.Side
                """));
        await app.AssertLedgerIsRightAsync();
        foreach (var browser in new[] { Branch, customer.Browser })
        {
            var seen = await ReadAsync(browser, id);
            Assert.Equal("Completed", seen.GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, seen.GetProperty("failureReason").ValueKind);
            Assert.InRange(seen.GetProperty("finishedAt").GetDateTimeOffset(), seen.GetProperty("createdAt").GetDateTimeOffset(), app.Clock.GetUtcNow());
        }

        Assert.Equal(["BANK-7"], await ReadBankReferenceAsync(id));
        Assert.Equal(HttpStatusCode.OK, (await customer.SendAsync(other.Phone, 10505)).StatusCode);
    }

    [Theory(DisplayName = "T013-AC-04: Failed makes it Failed with the reason, and no balance changes")]
    [InlineData(BankResult.Declined, "DeclinedByBank", "BANK-8")]
    [InlineData(BankResult.Unreachable, "BankUnreachable", null)]
    [InlineData(BankResult.TechnicalError, "TechnicalError", null)]
    public async Task Failed(BankResult result, string reason, string? bankReference)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync(500);
        var bank = await app.GetBankBalanceAsync();
        var id = await TopUpAsync(customer, 10005);

        Assert.Equal(BankResultOutcome.Applied, await ApplyAsync(id, result, bankReference));

        var seen = await ReadAsync(Branch, id);
        Assert.Equal("Failed", seen.GetProperty("status").GetString());
        Assert.Equal(reason, seen.GetProperty("failureReason").GetString());
        Assert.Equal(JsonValueKind.String, seen.GetProperty("finishedAt").ValueKind);
        Assert.Equal(new AccountBalance(500, 0), await app.GetBalanceAsync(customer));
        Assert.Equal(bank, await app.GetBankBalanceAsync());
        Assert.Equal(["0"], await app.Database.QueryAsync($"SELECT COUNT(*) FROM ledger.JournalEntries WHERE TransactionId = '{id}'"));
        Assert.Equal([bankReference ?? "-"], await ReadBankReferenceAsync(id));
        await app.AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T013, How 2: a result without the bank's reference keeps the one that is already saved")]
    public async Task Keeps_the_bank_reference()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await TopUpAsync(customer, 1000);
        await app.Database.QueryAsync($"UPDATE transactions.Transactions SET BankReference = 'BANK-9' WHERE Id = '{id}'");

        await ApplyAsync(id, BankResult.Unreachable);

        Assert.Equal(["BANK-9"], await ReadBankReferenceAsync(id));
    }

    [Theory(DisplayName = "T013-AC-05: the same result again, or a different one, changes nothing")]
    [InlineData(BankResult.Approved, BankResult.Approved)]
    [InlineData(BankResult.Approved, BankResult.Declined)]
    [InlineData(BankResult.Declined, BankResult.Approved)]
    [InlineData(BankResult.Declined, BankResult.Declined)]
    [InlineData(BankResult.Unreachable, BankResult.Approved)]
    public async Task Later_result_changes_nothing(BankResult first, BankResult later)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await TopUpAsync(customer, 10005);
        await ApplyAsync(id, first, "BANK-1");
        var saved = await app.ReadEverythingAsync();
        var seen = (await ReadAsync(Branch, id)).GetRawText();

        Assert.Equal(BankResultOutcome.AlreadyFinished, await ApplyAsync(id, later, "BANK-2"));

        Assert.Equal(saved, await app.ReadEverythingAsync());
        Assert.Equal(seen, (await ReadAsync(Branch, id)).GetRawText());
        Assert.Equal(["BANK-1"], await ReadBankReferenceAsync(id));
    }

    [Theory(DisplayName = "T013-AC-05: results at the same moment are applied once")]
    [InlineData(BankResult.Approved, BankResult.Approved)]
    [InlineData(BankResult.Approved, BankResult.Declined)]
    public async Task Results_at_the_same_moment(BankResult one, BankResult other)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await TopUpAsync(customer, 10005);

        // All of them see that it is Pending, and then all of them want to finish it.
        var outcomes = await app.AtTheSameMomentAsync(
            "transactions.Transactions",
            () => ApplyAsync(id, one), () => ApplyAsync(id, other), () => ApplyAsync(id, one), () => ApplyAsync(id, other));

        Assert.Single(outcomes, outcome => outcome == BankResultOutcome.Applied);
        Assert.Equal(3, outcomes.Count(outcome => outcome == BankResultOutcome.AlreadyFinished));
        var isCompleted = (await ReadAsync(Branch, id)).GetProperty("status").GetString() == "Completed";
        Assert.Equal(new AccountBalance(isCompleted ? 10005 : 0, 0), await app.GetBalanceAsync(customer));
        await app.AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "TDR-006: top-ups and transfers of the same wallets at the same moment all count, without a deadlock")]
    public async Task Different_operations_at_the_same_moment()
    {
        const int each = 3;
        using var first = await app.CreateCustomerWithMoneyAsync(1000);
        using var second = await app.CreateCustomerWithMoneyAsync(1000);
        var operations = new List<Func<Task<bool>>>();
        for (var number = 0; number < each; number++)
        {
            foreach (var (customer, other) in new[] { (first, second), (second, first) })
            {
                var id = await TopUpAsync(customer, 300);
                operations.Add(async () => await ApplyAsync(id, BankResult.Approved) == BankResultOutcome.Applied);
                operations.Add(async () => (await customer.SendAsync(other.Phone, 100)).StatusCode == HttpStatusCode.OK);
            }
        }

        var worked = await app.AtTheSameMomentAsync("ledger.Accounts", [.. operations]);

        Assert.All(worked, Assert.True);
        // A unit of work runs again after a deadlock, so more tries than results would mean that there was one.
        Assert.Equal(each * 2, _tries);
        Assert.Equal(new AccountBalance(1000 + (each * 300), 0), await app.GetBalanceAsync(first));
        Assert.Equal(new AccountBalance(1000 + (each * 300), 0), await app.GetBalanceAsync(second));
        await app.AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T013-AC-06: a phone number without a wallet is rejected with 404, and nothing is saved")]
    public async Task Refuses_a_number_without_a_wallet()
    {
        await app.AssertRefusedAsync(HttpStatusCode.NotFound, "wallet_not_found", () => Branch.TopUpAsync(Accounts.NewPhone(), 1000));
    }

    [Fact(DisplayName = "T013-AC-07: two branches top up the same wallet, and each transaction shows its own branch")]
    public async Task Shows_the_branch()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var (otherBranch, otherCode) = await app.CreateBranchAsync();
        using var loggedIn = otherBranch;

        var first = await TopUpAsync(customer, 1000);
        var second = await AssertAcceptedAsync(otherBranch.TopUpAsync(customer.Phone, 1000));

        Assert.Equal([await FindBranchIdAsync(_branchCode)], await ReadBranchAsync(first));
        Assert.Equal([await FindBranchIdAsync(otherCode)], await ReadBranchAsync(second));

        Task<List<string>> ReadBranchAsync(Guid id) => app.Database.QueryAsync($"SELECT BranchId FROM transactions.Transactions WHERE Id = '{id}'");
    }

    [Fact(DisplayName = "T013-AC-08: when the outbox message can't be saved, there is no transaction either, and the key can be used again")]
    public async Task Failed_outbox_saves_nothing()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var key = Guid.NewGuid().ToString();

        await WithRefusedAsync("bank.OutboxMessages", "AmountMinor <> 1234", () => app.AssertRefusedAsync(
            HttpStatusCode.InternalServerError, "internal_server_error", () => Branch.TopUpAsync(customer.Phone, 1234, key)));

        await AssertAcceptedAsync(Branch.TopUpAsync(customer.Phone, 1234, key));
    }

    [Fact(DisplayName = "architecture §9: when the ledger can't save a result, the top-up stays Pending, and the same result works later")]
    public async Task Failed_ledger_changes_nothing()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await TopUpAsync(customer, 1234);
        var before = await app.ReadEverythingAsync();

        await WithRefusedAsync("ledger.EntryLines", "AmountMinor <> 1234", () => Assert.ThrowsAnyAsync<Exception>(() => ApplyAsync(id, BankResult.Approved)));

        Assert.Equal(before, await app.ReadEverythingAsync());
        Assert.Equal(BankResultOutcome.Applied, await ApplyAsync(id, BankResult.Approved));
        Assert.Equal(new AccountBalance(1234, 0), await app.GetBalanceAsync(customer));
    }

    [Fact(DisplayName = "T013-AC-09: a repeated key for the same wallet gets 409 with the first transaction's ID and its status now")]
    public async Task Refuses_a_repeated_key()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        using var other = await app.CreateCustomerWithMoneyAsync();
        var key = Guid.NewGuid().ToString();
        var id = await AssertAcceptedAsync(Branch.TopUpAsync(customer.Phone, 1000, key));

        AssertIsFirst("Pending", await app.AssertRefusedAsync(
            HttpStatusCode.Conflict, "idempotency_key_used", () => Branch.TopUpAsync(customer.Phone, 1000, key)));
        // The key is checked before the amount.
        AssertIsFirst("Pending", await app.AssertRefusedAsync(
            HttpStatusCode.Conflict, "idempotency_key_used", () => Branch.TopUpAsync(customer.Phone, 1, key.ToUpperInvariant())));
        await ApplyAsync(id, BankResult.Approved);
        AssertIsFirst("Completed", await app.AssertRefusedAsync(
            HttpStatusCode.Conflict, "idempotency_key_used", () => Branch.TopUpAsync(customer.Phone, 1000, key)));

        // It is unique per wallet (TDR-006).
        await AssertAcceptedAsync(Branch.TopUpAsync(other.Phone, 1000, key));

        void AssertIsFirst(string status, JsonElement problem)
        {
            Assert.Equal(id, problem.GetProperty("transactionId").GetGuid());
            Assert.Equal(status, problem.GetProperty("transactionStatus").GetString());
        }
    }

    [Fact(DisplayName = "T013-AC-09: the same request at the same moment is accepted once, and the others get 409")]
    public async Task Same_request_at_the_same_moment()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var key = Guid.NewGuid().ToString();

        var answers = await app.AtTheSameMomentAsync(
            "transactions.Transactions", [.. Enumerable.Repeat(() => Branch.TopUpAsync(customer.Phone, 1000, key), 4)]);

        var id = await AssertAcceptedAsync(Task.FromResult(Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.Accepted)));
        foreach (var repeated in answers.Where(answer => answer.StatusCode != HttpStatusCode.Accepted))
        {
            var problem = await Problem.AssertAsync(repeated, HttpStatusCode.Conflict, "idempotency_key_used");
            Assert.Equal(id, problem.GetProperty("transactionId").GetGuid());
        }

        Assert.Equal(["1"], await app.Database.QueryAsync($"""
            SELECT COUNT(*) FROM bank.OutboxMessages m JOIN transactions.Transactions t ON t.Id = m.TransactionId WHERE t.WalletId = {customer.Wallet.Id}
            """));
    }

    [Theory(DisplayName = "T013-AC-10: 1.00 and 50,000.00 EGP are accepted, and anything outside is rejected with 400")]
    [InlineData(100, true)]
    [InlineData(5_000_000, true)]
    [InlineData(99, false)]
    [InlineData(5_000_001, false)]
    [InlineData(0, false)]
    [InlineData(-100, false)]
    [InlineData(null, false)]
    public async Task Amount_limits(int? amountMinor, bool accepted)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        if (accepted)
        {
            await AssertAcceptedAsync(Branch.TopUpAsync(customer.Phone, amountMinor));
            return;
        }

        var problem = await app.AssertRefusedAsync(
            HttpStatusCode.BadRequest, "invalid_input", () => Branch.TopUpAsync(customer.Phone, amountMinor));
        Assert.Equal(["amountMinor"], SavedState.FieldsOf(problem));
    }

    [Fact(DisplayName = "TDR-018: a wrong phone number and a wrong amount are named at once, and a fraction is rejected")]
    public async Task Refuses_wrong_fields()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();

        var problem = await app.AssertRefusedAsync(HttpStatusCode.BadRequest, "invalid_input", () => Branch.TopUpAsync("01312345678", 1));
        Assert.Equal(["amountMinor", "phoneNumber"], SavedState.FieldsOf(problem));
        await app.AssertRefusedAsync(HttpStatusCode.BadRequest, "bad_request", () => Branch.PostOperationAsync(
            "/api/top-ups", $$"""{"phoneNumber": "{{customer.Phone}}", "amountMinor": 100.5}""", Guid.NewGuid().ToString()));
    }

    [Theory(DisplayName = "TDR-006: without an Idempotency-Key, or with one that isn't a GUID, the top-up is rejected with 400")]
    [InlineData(null)]
    [InlineData("order-1")]
    public async Task Refuses_a_missing_key(string? key)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();

        var problem = await app.AssertRefusedAsync(HttpStatusCode.BadRequest, "invalid_input", () => Branch.PostOperationAsync(
            "/api/top-ups", JsonSerializer.Serialize(new { phoneNumber = customer.Phone, amountMinor = 1000 }), key));

        Assert.Equal(["Idempotency-Key"], SavedState.FieldsOf(problem));
    }

    [Fact(DisplayName = "T013-AC-11: a customer and an admin get 403, and someone who isn't logged in gets 401")]
    public async Task Only_for_branches()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        using var admin = await app.CreateAdminAsync();
        using var nobody = app.CreateBrowser();

        await app.AssertRefusedAsync(HttpStatusCode.Forbidden, "forbidden", () => customer.Browser.TopUpAsync(customer.Phone, 1000));
        await app.AssertRefusedAsync(HttpStatusCode.Forbidden, "forbidden", () => admin.TopUpAsync(customer.Phone, 1000));
        await app.AssertRefusedAsync(HttpStatusCode.Unauthorized, "unauthorized", () => nobody.TopUpAsync(customer.Phone, 1000));
    }

    [Fact(DisplayName = "AC-AU-08: a branch that is disabled while it is logged in can't make a top-up")]
    public async Task Refuses_a_disabled_branch()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        using var admin = await app.CreateAdminAsync();
        await AssertAcceptedAsync(Branch.TopUpAsync(customer.Phone, 1000));

        Assert.True((await admin.DisableBranchAsync(_branchCode)).IsSuccessStatusCode);

        await app.AssertRefusedAsync(HttpStatusCode.Unauthorized, "unauthorized", () => Branch.TopUpAsync(customer.Phone, 1000));
    }

    [Fact(DisplayName = "T013-AC-12: a branch gets the same 404 for another branch's operation and a transfer as for one that doesn't exist")]
    public async Task Hides_the_operations_of_others()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync(1000);
        using var other = await app.CreateCustomerWithMoneyAsync();
        var (otherBranch, _) = await app.CreateBranchAsync();
        using var loggedIn = otherBranch;
        var topUp = await TopUpAsync(customer, 1000);
        var transfer = (await (await customer.SendAsync(other.Phone, 1000)).Content.ReadFromJsonAsync<JsonElement>(Cancellation))
            .GetProperty("transactionId").GetGuid();
        var unknown = await ReadNotFoundAsync(otherBranch, Guid.NewGuid());

        Assert.Equal(unknown, await ReadNotFoundAsync(otherBranch, topUp));
        Assert.Equal(unknown, await ReadNotFoundAsync(otherBranch, transfer));
        Assert.Equal(unknown, await ReadNotFoundAsync(Branch, transfer));
        Assert.Equal(unknown, await ReadNotFoundAsync(other.Browser, topUp));

        static async Task<string> ReadNotFoundAsync(HttpClient browser, Guid id)
        {
            var problem = await Problem.AssertAsync(
                await browser.GetAsync($"/api/transactions/{id}", Cancellation), HttpStatusCode.NotFound, "not_found");
            return string.Join(", ", problem.EnumerateObject().Where(field => field.Name != "traceId"));
        }
    }

    [Fact(DisplayName = "TDR-009 §8: when the connection breaks just after the commit, the branch still hears that the top-up was accepted")]
    public async Task Lost_answer_after_saving()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        app.LostCommit.AfterSaving = true;

        var id = await TopUpAsync(customer, 1000);

        Assert.False(app.LostCommit.AfterSaving, "The connection wasn't broken.");
        Assert.Equal([$"{id}"], await app.Database.QueryAsync($"""
            SELECT LOWER(m.TransactionId) FROM bank.OutboxMessages m
            JOIN transactions.Transactions t ON t.Id = m.TransactionId WHERE t.WalletId = {customer.Wallet.Id}
            """));
    }

    [Fact(DisplayName = "TDR-009 §8: when the connection breaks just before the commit, nothing is saved, and the same key works")]
    public async Task Lost_connection_before_saving()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var key = Guid.NewGuid().ToString();
        app.LostCommit.BeforeSaving = true;

        await app.AssertRefusedAsync(
            HttpStatusCode.InternalServerError, "internal_server_error", () => Branch.TopUpAsync(customer.Phone, 1000, key));

        Assert.False(app.LostCommit.BeforeSaving, "The connection wasn't broken.");
        await AssertAcceptedAsync(Branch.TopUpAsync(customer.Phone, 1000, key));
    }

    [Fact(DisplayName = "TDR-010: a result for a transaction that doesn't exist changes nothing")]
    public async Task Unknown_transaction()
    {
        var before = await app.ReadEverythingAsync();

        Assert.Equal(BankResultOutcome.UnknownTransaction, await ApplyAsync(Guid.NewGuid(), BankResult.Approved));

        Assert.Equal(before, await app.ReadEverythingAsync());
    }

    [Fact(DisplayName = "TDR-007: a bank result and an outbox message are refused outside a unit of work")]
    public async Task Needs_a_unit_of_work()
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        var id = await TopUpAsync(customer, 1000);
        var before = await app.ReadEverythingAsync();
        await using var scope = app.CreateScope();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactions>();
        var outbox = scope.ServiceProvider.GetRequiredService<IBankOutbox>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => transactions.ApplyBankResultAsync(id, BankResult.Approved, null, Cancellation));
        await Assert.ThrowsAsync<InvalidOperationException>(() => outbox.AddAsync(BankRequestType.Deposit, Guid.NewGuid(), 1000, Cancellation));

        Assert.Equal(before, await app.ReadEverythingAsync());
    }

    [Theory(DisplayName = "TDR-007: the database itself refuses a top-up without a branch, and a message that can't be right")]
    [InlineData("transactions.Transactions", "Id", "BranchId = NULL", "CK_Transactions_BranchId")]
    [InlineData("bank.OutboxMessages", "TransactionId", "Type = 3", "CK_OutboxMessages_Type")]
    [InlineData("bank.OutboxMessages", "TransactionId", "AmountMinor = 0", "CK_OutboxMessages_AmountMinor")]
    [InlineData("bank.OutboxMessages", "TransactionId", "Status = 4", "CK_OutboxMessages_Status")]
    [InlineData("bank.OutboxMessages", "TransactionId", "Attempts = -1", "CK_OutboxMessages_Attempts")]
    [InlineData("bank.OutboxMessages", "TransactionId", "Status = 2", "CK_OutboxMessages_SentAt")]
    [InlineData("bank.OutboxMessages", "TransactionId", "SentAt = CreatedAt", "CK_OutboxMessages_SentAt")]
    [InlineData("bank.OutboxMessages", "TransactionId", "TransactionId = (SELECT MIN(TransactionId) FROM bank.OutboxMessages WHERE TransactionId <> '{0}')", "IX_OutboxMessages_TransactionId")]
    public async Task Database_refuses_wrong_values(string table, string idColumn, string change, string constraint)
    {
        using var customer = await app.CreateCustomerWithMoneyAsync();
        await TopUpAsync(customer, 1000);
        var id = await TopUpAsync(customer, 1000);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            app.Database.QueryAsync($"UPDATE {table} SET {change.Replace("{0}", id.ToString())} WHERE {idColumn} = '{id}'"));

        Assert.Contains(constraint, error.Message);
    }

    [Fact(DisplayName = "PRD-002 §2: the database itself refuses a transfer with a branch")]
    public async Task Database_refuses_a_transfer_with_a_branch()
    {
        using var sender = await app.CreateCustomerWithMoneyAsync(1000);
        using var recipient = await app.CreateCustomerWithMoneyAsync();
        Assert.Equal(HttpStatusCode.OK, (await sender.SendAsync(recipient.Phone, 1000)).StatusCode);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            app.Database.QueryAsync($"UPDATE transactions.Transactions SET BranchId = 1 WHERE WalletId = {sender.Wallet.Id}"));

        Assert.Contains("CK_Transactions_BranchId", error.Message);
    }

    private static async Task<Guid> AssertAcceptedAsync(Task<HttpResponseMessage> topUp)
    {
        var answer = await topUp;
        Assert.Equal(HttpStatusCode.Accepted, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("transactionId").GetGuid();
    }

    private static async Task<JsonElement> ReadAsync(HttpClient browser, Guid id)
    {
        var answer = await browser.GetAsync($"/api/transactions/{id}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return await answer.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private Task<Guid> TopUpAsync(CustomerWithMoney customer, long amountMinor) =>
        AssertAcceptedAsync(Branch.TopUpAsync(customer.Phone, amountMinor));

    /// <summary>Like the worker and the webhook will do it.</summary>
    private async Task<BankResultOutcome> ApplyAsync(Guid id, BankResult result, string? bankReference = null)
    {
        await using var scope = app.CreateScope();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactions>();
        BankResultOutcome? outcome = null;
        await scope.ServiceProvider.GetRequiredService<UnitOfWork>().ExecuteAsync(
            async () =>
            {
                Interlocked.Increment(ref _tries);
                outcome = await transactions.ApplyBankResultAsync(id, result, bankReference, Cancellation);
            },
            Cancellation);
        return outcome!.Value;
    }

    /// <summary>During the work, the table refuses every new row that breaks the rule.</summary>
    private async Task WithRefusedAsync(string table, string rule, Func<Task> work)
    {
        await app.Database.QueryAsync($"ALTER TABLE {table} WITH NOCHECK ADD CONSTRAINT Refuse_this CHECK ({rule})");
        try
        {
            await work();
        }
        finally
        {
            await app.Database.QueryAsync($"ALTER TABLE {table} DROP CONSTRAINT Refuse_this");
        }
    }

    private Task<List<string>> ReadBankReferenceAsync(Guid id) =>
        app.Database.QueryAsync($"SELECT ISNULL(BankReference, '-') FROM transactions.Transactions WHERE Id = '{id}'");

    private async Task<string> FindBranchIdAsync(string code) =>
        Assert.Single(await app.Database.QueryAsync($"SELECT Id FROM [identity].AspNetUsers WHERE UserName = '{code}'"));
}
