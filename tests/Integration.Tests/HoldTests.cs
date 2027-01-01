using EWallet.Ledger.Contracts;
using EWallet.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

/// <summary>Holds, the available balance, and debits that arrive at the same moment (TDR-005, TDR-006).</summary>
public sealed class HoldTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const long Bank = ILedger.CompanyBankAccountId;

    private const string EverythingSaved = """
        SELECT CONCAT('account ', Id, ' ', Kind, ' ', Balance, ' ', HeldAmount) FROM ledger.Accounts
        UNION ALL SELECT CONCAT('hold ', Id, ' ', AccountId, ' ', TransactionId, ' ', AmountMinor, ' ', Status) FROM ledger.Holds
        UNION ALL SELECT CONCAT('entry ', Id, ' ', TransactionId) FROM ledger.JournalEntries
        UNION ALL SELECT CONCAT('line ', Id, ' ', JournalEntryId, ' ', AccountId, ' ', Side, ' ', AmountMinor) FROM ledger.EntryLines
        ORDER BY 1
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "T003-AC-01: a hold lowers the available balance by its amount, and the balance stays")]
    public async Task Hold_lowers_the_available_balance()
    {
        var wallet = await CreateWalletAsync(10000);

        await PlaceAsync(wallet, 7000);

        var balance = await GetBalanceAsync(wallet);
        Assert.Equal(new AccountBalance(10000, 7000), balance);
        Assert.Equal(3000, balance.AvailableMinor);
        await AssertLedgerIsRightAsync();
    }

    [Theory(DisplayName = "T003-AC-02: a hold equal to the available balance is accepted; one piaster more is refused, and nothing is saved")]
    [InlineData(0)]
    [InlineData(4000)]
    public async Task Hold_up_to_the_available_balance(long alreadyHeld)
    {
        var wallet = await CreateWalletAsync(10000);
        if (alreadyHeld > 0)
        {
            await PlaceAsync(wallet, alreadyHeld);
        }

        var available = 10000 - alreadyHeld;
        await AssertRefusedAsync<InsufficientFundsException>(ledger =>
            ledger.PlaceHoldAsync(Guid.NewGuid(), wallet, available + 1, Cancellation));

        await PlaceAsync(wallet, available);
        Assert.Equal(0, (await GetBalanceAsync(wallet)).AvailableMinor);
    }

    [Fact(DisplayName = "T003-AC-03: capturing a hold posts the entry, lowers the balance and closes the hold; the ledger total is 0")]
    public async Task Capture_takes_the_money()
    {
        var wallet = await CreateWalletAsync(10000);
        var bankBefore = (await GetBalanceAsync(Bank)).BalanceMinor;
        var transaction = await PlaceAsync(wallet, 6000);
        // Nothing is available now, so the capture must spend the held money itself, and only its own hold.
        var other = await PlaceAsync(wallet, 4000);

        await InUnitAsync(ledger => ledger.CaptureHoldAsync(transaction, Cancellation));

        Assert.Equal(new AccountBalance(4000, 4000), await GetBalanceAsync(wallet));
        Assert.Equal(bankBefore - 6000, (await GetBalanceAsync(Bank)).BalanceMinor);
        Assert.Equal(["2"], await app.Database.QueryAsync($"SELECT Status FROM ledger.Holds WHERE TransactionId = '{transaction}'"));
        Assert.Equal(["1"], await app.Database.QueryAsync($"SELECT Status FROM ledger.Holds WHERE TransactionId = '{other}'"));
        Assert.Equal(
            [$"{wallet} 1 6000", "1 2 6000"],
            await app.Database.QueryAsync($"""
                SELECT CONCAT(l.AccountId, ' ', l.Side, ' ', l.AmountMinor) FROM ledger.EntryLines l
                JOIN ledger.JournalEntries e ON e.Id = l.JournalEntryId WHERE e.TransactionId = '{transaction}' ORDER BY l.Side
                """));
        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T003-AC-04: releasing a hold brings the available balance back and posts nothing")]
    public async Task Release_gives_the_money_back()
    {
        var wallet = await CreateWalletAsync(10000);
        var before = await GetBalanceAsync(wallet);
        var transaction = await PlaceAsync(wallet, 7000);

        await InUnitAsync(ledger => ledger.ReleaseHoldAsync(transaction, Cancellation));

        Assert.Equal(before, await GetBalanceAsync(wallet));
        Assert.Equal(["3"], await app.Database.QueryAsync($"SELECT Status FROM ledger.Holds WHERE TransactionId = '{transaction}'"));
        Assert.Empty(await app.Database.QueryAsync($"SELECT Id FROM ledger.JournalEntries WHERE TransactionId = '{transaction}'"));
        await AssertLedgerIsRightAsync();
    }

    [Theory(DisplayName = "T003-AC-05: a captured or released hold can't be closed again")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Closed_hold_stays_closed(bool captureFirst, bool captureAgain)
    {
        var wallet = await CreateWalletAsync(10000);
        var transaction = await PlaceAsync(wallet, 4000);
        // This hold is still active, so without the check its money could be taken by mistake.
        await PlaceAsync(wallet, 5000);
        await InUnitAsync(ledger => CloseAsync(ledger, transaction, captureFirst));

        var error = await AssertRefusedAsync<InvalidOperationException>(ledger => CloseAsync(ledger, transaction, captureAgain));

        Assert.Contains("no active hold", error.Message);
    }

    [Fact(DisplayName = "T003-AC-05: when a hold is captured and released at the same moment, only one of them happens")]
    public async Task Hold_is_closed_once_at_the_same_moment()
    {
        for (var round = 0; round < 10; round++)
        {
            var wallet = await CreateWalletAsync(10000);
            var transaction = await PlaceAsync(wallet, 5000);

            var errors = await AtTheSameMomentAsync(
                ledger => ledger.CaptureHoldAsync(transaction, Cancellation),
                ledger => ledger.ReleaseHoldAsync(transaction, Cancellation));

            Assert.IsType<InvalidOperationException>(Assert.Single(errors, error => error is not null));
            Assert.Equal(new AccountBalance(errors[0] is null ? 5000 : 10000, 0), await GetBalanceAsync(wallet));
        }

        await AssertLedgerIsRightAsync();
    }

    [Theory(DisplayName = "T003-AC-06: a debit above the available balance is refused, even when the balance would cover it")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Debit_up_to_the_available_balance(bool toAnotherWallet)
    {
        var wallet = await CreateWalletAsync(10000);
        var receiver = toAnotherWallet ? await CreateWalletAsync(0) : Bank;
        await PlaceAsync(wallet, 7000);

        await AssertRefusedAsync<InsufficientFundsException>(ledger =>
            ledger.PostAsync(Guid.NewGuid(), Transfer(wallet, receiver, 3001), Cancellation));

        await InUnitAsync(ledger => ledger.PostAsync(Guid.NewGuid(), Transfer(wallet, receiver, 3000), Cancellation));
        Assert.Equal(new AccountBalance(7000, 7000), await GetBalanceAsync(wallet));
        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T003-AC-06: a refused debit changes nothing, even if the caller goes on and saves the rest")]
    public async Task Refused_debit_leaves_nothing_behind()
    {
        // The receiver has the lower ID, so its row comes first. It must not get the money before the check.
        var receiver = await CreateWalletAsync(0);
        var wallet = await CreateWalletAsync(10000);
        var before = await app.Database.QueryAsync(EverythingSaved);

        await InUnitAsync(ledger => Assert.ThrowsAsync<InsufficientFundsException>(() =>
            ledger.PostAsync(Guid.NewGuid(), Transfer(wallet, receiver, 10001), Cancellation)));

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Theory(DisplayName = "T003-AC-07: with 100 EGP, two requests for 70 EGP at the same moment: exactly one is accepted")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task Same_money_is_never_used_twice(bool firstHolds, bool secondHolds)
    {
        var receiver = await CreateWalletAsync(0);
        for (var round = 0; round < 10; round++)
        {
            var wallet = await CreateWalletAsync(10000);
            Task UseAsync(ILedger ledger, bool hold) => hold
                ? ledger.PlaceHoldAsync(Guid.NewGuid(), wallet, 7000, Cancellation)
                : ledger.PostAsync(Guid.NewGuid(), Transfer(wallet, receiver, 7000), Cancellation);

            var errors = await AtTheSameMomentAsync(ledger => UseAsync(ledger, firstHolds), ledger => UseAsync(ledger, secondHolds));

            Assert.IsType<InsufficientFundsException>(Assert.Single(errors, error => error is not null));
            Assert.Equal(3000, (await GetBalanceAsync(wallet)).AvailableMinor);
        }

        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "T003-AC-08: many transfers in both directions at the same moment all finish, without a deadlock")]
    public async Task Transfers_in_both_directions_finish()
    {
        const int transfers = 40;
        var first = await CreateWalletAsync(100_000);
        var second = await CreateWalletAsync(100_000);
        var attempts = 0;

        await Task.WhenAll(Enumerable.Range(0, transfers).Select(i => Task.Run(() => InUnitAsync(ledger =>
        {
            Interlocked.Increment(ref attempts);
            return ledger.PostAsync(
                Guid.NewGuid(), i % 2 == 0 ? Transfer(first, second, 300) : Transfer(second, first, 100), Cancellation);
        }))));

        // A unit of work runs again after a deadlock, so more attempts than transfers would mean that there was one.
        Assert.Equal(transfers, attempts);
        Assert.Equal(100_000 - (20 * 200), (await GetBalanceAsync(first)).BalanceMinor);
        Assert.Equal(100_000 + (20 * 200), (await GetBalanceAsync(second)).BalanceMinor);
        await AssertLedgerIsRightAsync();
    }

    [Fact(DisplayName = "TDR-006: captures and top-ups of one wallet at the same moment all finish, without a deadlock")]
    public async Task Captures_and_top_ups_finish()
    {
        const int each = 20;
        var wallet = await CreateWalletAsync(each * 100);
        var holds = new List<Guid>();
        for (var i = 0; i < each; i++)
        {
            holds.Add(await PlaceAsync(wallet, 100));
        }

        var attempts = 0;
        Task RunAsync(Func<ILedger, Task> work) => Task.Run(() => InUnitAsync(ledger =>
        {
            Interlocked.Increment(ref attempts);
            return work(ledger);
        }));

        await Task.WhenAll(holds.SelectMany(hold => new[]
        {
            RunAsync(ledger => ledger.CaptureHoldAsync(hold, Cancellation)),
            RunAsync(ledger => ledger.PostAsync(Guid.NewGuid(), Transfer(Bank, wallet, 50), Cancellation)),
        }));

        Assert.Equal(each * 2, attempts);
        Assert.Equal(new AccountBalance(each * 50, 0), await GetBalanceAsync(wallet));
        await AssertLedgerIsRightAsync();
    }

    [Theory(DisplayName = "T003-AC-09: the database itself refuses bad amounts and bad holds")]
    [InlineData("INSERT ledger.Accounts (Kind, Balance, HeldAmount) VALUES (2, 100, 101)", "CK_Accounts_Available")]
    [InlineData("INSERT ledger.Accounts (Kind, Balance, HeldAmount) VALUES (2, -1, 0)", "CK_Accounts_Available")]
    [InlineData("INSERT ledger.Accounts (Kind, Balance, HeldAmount) VALUES (2, 100, -1)", "CK_Accounts_HeldAmount")]
    [InlineData("INSERT ledger.Holds (AccountId, TransactionId, AmountMinor, Status) VALUES (1, NEWID(), 0, 1)", "CK_Holds_AmountMinor")]
    [InlineData("INSERT ledger.Holds (AccountId, TransactionId, AmountMinor, Status) VALUES (1, NEWID(), 1, 0)", "CK_Holds_Status")]
    [InlineData("INSERT ledger.Holds (AccountId, TransactionId, AmountMinor, Status) VALUES (1, NEWID(), 1, 4)", "CK_Holds_Status")]
    [InlineData("INSERT ledger.Holds (AccountId, TransactionId, AmountMinor, Status) VALUES (-1, NEWID(), 1, 1)", "FK_Holds_Accounts")]
    [InlineData("""
        DECLARE @transaction uniqueidentifier = NEWID();
        INSERT ledger.Holds (AccountId, TransactionId, AmountMinor, Status) VALUES (1, @transaction, 1, 3), (1, @transaction, 1, 3)
        """, "IX_Holds_TransactionId")]
    public async Task Database_refuses_bad_rows(string sql, string constraint)
    {
        var error = await Assert.ThrowsAsync<SqlException>(() => app.Database.QueryAsync(sql));

        Assert.Contains(constraint, error.Message);
    }

    [Fact(DisplayName = "T003-AC-10: the held amount equals the sum of the account's active holds")]
    public async Task Held_amount_is_the_sum_of_the_active_holds()
    {
        var wallet = await CreateWalletAsync(10000);
        var captured = await PlaceAsync(wallet, 1000);
        var released = await PlaceAsync(wallet, 2000);
        await PlaceAsync(wallet, 3000);
        await PlaceAsync(wallet, 500);

        await InUnitAsync(ledger => ledger.CaptureHoldAsync(captured, Cancellation));
        await InUnitAsync(ledger => ledger.ReleaseHoldAsync(released, Cancellation));

        Assert.Equal(new AccountBalance(9000, 3500), await GetBalanceAsync(wallet));
        await AssertLedgerIsRightAsync();
    }

    [Theory(DisplayName = "TDR-005: a hold needs an amount above 0")]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Refuses_a_hold_without_an_amount(long amount)
    {
        var wallet = await CreateWalletAsync(10000);

        await AssertRefusedAsync<ArgumentOutOfRangeException>(ledger =>
            ledger.PlaceHoldAsync(Guid.NewGuid(), wallet, amount, Cancellation));
    }

    [Theory(DisplayName = "TDR-005: only a customer account that exists can have a hold")]
    [InlineData(Bank)]
    [InlineData(999_999)]
    public async Task Refuses_a_hold_on_another_account(long account)
    {
        var error = await AssertRefusedAsync<InvalidOperationException>(ledger =>
            ledger.PlaceHoldAsync(Guid.NewGuid(), account, 1, Cancellation));

        Assert.Contains($"account {account}", error.Message);
    }

    [Theory(DisplayName = "TDR-005: a transaction has at most one hold, also after that hold is closed")]
    [InlineData("still active")]
    [InlineData("captured")]
    [InlineData("released")]
    public async Task Refuses_a_second_hold(string first)
    {
        var wallet = await CreateWalletAsync(10000);
        var transaction = await PlaceAsync(wallet, 1000);
        if (first != "still active")
        {
            await InUnitAsync(ledger => CloseAsync(ledger, transaction, capture: first == "captured"));
        }

        var error = await AssertRefusedAsync<InvalidOperationException>(ledger =>
            ledger.PlaceHoldAsync(transaction, wallet, 1000, Cancellation));

        Assert.Contains("already has a hold", error.Message);
    }

    [Fact(DisplayName = "TDR-005: two holds for one transaction at the same moment: exactly one is accepted")]
    public async Task Refuses_a_second_hold_at_the_same_moment()
    {
        var wallet = await CreateWalletAsync(10000);
        var transaction = Guid.NewGuid();
        Task HoldAsync(ILedger ledger) => ledger.PlaceHoldAsync(transaction, wallet, 1000, Cancellation);

        var errors = await AtTheSameMomentAsync(HoldAsync, HoldAsync);

        Assert.IsType<InvalidOperationException>(Assert.Single(errors, error => error is not null));
        Assert.Equal(new AccountBalance(10000, 1000), await GetBalanceAsync(wallet));
    }

    [Fact(DisplayName = "TDR-005: a transaction without a hold has nothing to capture or release")]
    public async Task Refuses_to_close_an_unknown_hold()
    {
        await AssertRefusedAsync<InvalidOperationException>(ledger => ledger.CaptureHoldAsync(Guid.NewGuid(), Cancellation));
        await AssertRefusedAsync<InvalidOperationException>(ledger => ledger.ReleaseHoldAsync(Guid.NewGuid(), Cancellation));
    }

    [Theory(DisplayName = "TDR-012: a failure later in the same unit of work saves nothing of the hold")]
    [InlineData("place")]
    [InlineData("capture")]
    [InlineData("release")]
    public async Task Failure_later_saves_nothing(string step)
    {
        var wallet = await CreateWalletAsync(10000);
        var transaction = await PlaceAsync(wallet, 1000);

        await AssertRefusedAsync<NotSupportedException>(async ledger =>
        {
            await StepAsync(ledger, step, wallet, transaction);
            throw new NotSupportedException("The rest of the operation failed.");
        });
    }

    [Theory(DisplayName = "TDR-012: a hold outside a unit of work is refused, because it could be saved only in part")]
    [InlineData("place")]
    [InlineData("capture")]
    [InlineData("release")]
    public async Task Refuses_a_hold_outside_a_unit_of_work(string step)
    {
        var wallet = await CreateWalletAsync(10000);
        var transaction = await PlaceAsync(wallet, 1000);
        var before = await app.Database.QueryAsync(EverythingSaved);
        await using var scope = app.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedger>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StepAsync(ledger, step, wallet, transaction));

        Assert.Contains("unit of work", error.Message);
        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    private static JournalLine[] Transfer(long from, long to, long amountMinor) =>
        [new(from, EntrySide.Debit, amountMinor), new(to, EntrySide.Credit, amountMinor)];

    private static Task CloseAsync(ILedger ledger, Guid transaction, bool capture) => capture
        ? ledger.CaptureHoldAsync(transaction, Cancellation)
        : ledger.ReleaseHoldAsync(transaction, Cancellation);

    private static Task StepAsync(ILedger ledger, string step, long wallet, Guid transaction) => step switch
    {
        "place" => ledger.PlaceHoldAsync(Guid.NewGuid(), wallet, 2000, Cancellation),
        "capture" => ledger.CaptureHoldAsync(transaction, Cancellation),
        _ => ledger.ReleaseHoldAsync(transaction, Cancellation),
    };

    private async Task<long> CreateWalletAsync(long amountMinor)
    {
        long wallet = 0;
        await InUnitAsync(async ledger =>
        {
            wallet = await ledger.CreateCustomerAccountAsync(Cancellation);
            if (amountMinor > 0)
            {
                await ledger.PostAsync(Guid.NewGuid(), Transfer(Bank, wallet, amountMinor), Cancellation);
            }
        });
        return wallet;
    }

    private async Task<Guid> PlaceAsync(long wallet, long amountMinor)
    {
        var transaction = Guid.NewGuid();
        await InUnitAsync(ledger => ledger.PlaceHoldAsync(transaction, wallet, amountMinor, Cancellation));
        return transaction;
    }

    private async Task<AccountBalance> GetBalanceAsync(long account)
    {
        await using var scope = app.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ILedger>().GetBalanceAsync(account, Cancellation);
    }

    /// <summary>Runs the work the way a request does: in its own scope, in one unit of work.</summary>
    private async Task InUnitAsync(Func<ILedger, Task> work)
    {
        await using var scope = app.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedger>();
        await scope.ServiceProvider.GetRequiredService<UnitOfWork>().ExecuteAsync(() => work(ledger), Cancellation);
    }

    /// <summary>Starts all the work only when every unit of work is open, and returns each one's error, or null.</summary>
    private async Task<Exception?[]> AtTheSameMomentAsync(params Func<ILedger, Task>[] works)
    {
        var allOpen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var open = 0;
        return await Task.WhenAll(works.Select(work => Record.ExceptionAsync(() => InUnitAsync(async ledger =>
        {
            if (Interlocked.Increment(ref open) == works.Length)
            {
                allOpen.SetResult();
            }

            await allOpen.Task.WaitAsync(TimeSpan.FromSeconds(30), Cancellation);
            await work(ledger);
        })).AsTask()));
    }

    private async Task<TError> AssertRefusedAsync<TError>(Func<ILedger, Task> work)
        where TError : Exception
    {
        var before = await app.Database.QueryAsync(EverythingSaved);

        var error = await Assert.ThrowsAsync<TError>(() => InUnitAsync(work));

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
        return error;
    }

    /// <summary>The total is 0, and every balance and held amount can be worked out again from the saved rows.</summary>
    private async Task AssertLedgerIsRightAsync()
    {
        Assert.Equal(["0"], await app.Database.QueryAsync(
            "SELECT SUM(CASE Kind WHEN 1 THEN Balance ELSE -Balance END) FROM ledger.Accounts"));
        Assert.Empty(await app.Database.QueryAsync("""
            SELECT a.Id FROM ledger.Accounts a
            WHERE a.Balance <> CASE a.Kind WHEN 1 THEN 1 ELSE -1 END * (
                SELECT COALESCE(SUM(CASE l.Side WHEN 1 THEN l.AmountMinor ELSE -l.AmountMinor END), 0)
                FROM ledger.EntryLines l WHERE l.AccountId = a.Id)
            OR a.HeldAmount <> (SELECT COALESCE(SUM(h.AmountMinor), 0) FROM ledger.Holds h WHERE h.AccountId = a.Id AND h.Status = 1)
            """));
    }
}
