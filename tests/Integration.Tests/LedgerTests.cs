using EWallet.Ledger;
using EWallet.Ledger.Contracts;
using EWallet.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

public sealed class LedgerTests(RunningApp app) : IClassFixture<RunningApp>
{
    private const long Bank = ILedger.CompanyBankAccountId;

    private const string DebitsMinusCredits =
        "SELECT COALESCE(SUM(CASE Side WHEN 1 THEN AmountMinor ELSE -AmountMinor END), 0) FROM ledger.EntryLines";

    private const string AssetsMinusLiabilities =
        "SELECT SUM(CASE Kind WHEN 1 THEN Balance ELSE -Balance END) FROM ledger.Accounts";

    private const string EverythingSaved = """
        SELECT CONCAT('account ', Id, ' ', Kind, ' ', Balance) FROM ledger.Accounts
        UNION ALL SELECT CONCAT('entry ', Id, ' ', TransactionId, ' ', PostedAt) FROM ledger.JournalEntries
        UNION ALL SELECT CONCAT('line ', Id, ' ', JournalEntryId, ' ', AccountId, ' ', Side, ' ', AmountMinor) FROM ledger.EntryLines
        ORDER BY 1
        """;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "T002-AC-03: an entry that isn't balanced is refused, and nothing is saved")]
    [InlineData(10000, 9999)]
    [InlineData(10000, 10001)]
    [InlineData(10000, null)]
    [InlineData(null, 10000)]
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(-10000, -10000)]
    public async Task Refuses_an_unbalanced_entry(int? debit, int? credit)
    {
        var wallet = await CreateWalletAsync();
        List<JournalLine> lines = [];
        if (debit is not null)
        {
            lines.Add(new(Bank, EntrySide.Debit, debit.Value));
        }

        if (credit is not null)
        {
            lines.Add(new(wallet, EntrySide.Credit, credit.Value));
        }

        var before = await app.Database.QueryAsync(EverythingSaved);

        await Assert.ThrowsAsync<ArgumentException>(() => PostAsync([.. lines]));

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Fact(DisplayName = "T002-AC-03: an entry for an account that doesn't exist is refused, and nothing is saved")]
    public async Task Refuses_an_unknown_account()
    {
        var before = await app.Database.QueryAsync(EverythingSaved);

        await Assert.ThrowsAsync<InvalidOperationException>(() => PostAsync(TopUp(wallet: 999_999, 10000)));

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Fact(DisplayName = "TDR-005: the balance of an account that doesn't exist is refused, and the error names the account")]
    public async Task Refuses_the_balance_of_an_unknown_account()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => GetBalanceAsync(999_999));

        Assert.Contains("999999", error.Message);
    }

    [Fact(DisplayName = "T002-AC-04: 100 EGP from the bank account to a wallet raises both balances, and the ledger total is 0")]
    public async Task Entry_raises_both_balances()
    {
        var wallet = await CreateWalletAsync();
        var transaction = Guid.NewGuid();
        var bankBefore = await GetBalanceAsync(Bank);
        var start = DateTimeOffset.UtcNow;

        await PostAsync(TopUp(wallet, 10000), transaction);

        Assert.Equal(bankBefore + 10000, await GetBalanceAsync(Bank));
        Assert.Equal(10000, await GetBalanceAsync(wallet));
        await AssertLedgerTotalIsZeroAsync();

        await using var scope = app.CreateScope();
        var entry = await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().JournalEntries.AsNoTracking()
            .Include(e => e.Lines).SingleAsync(e => e.TransactionId == transaction, Cancellation);
        Assert.InRange(entry.PostedAt, start, DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, entry.PostedAt.Offset);
        Assert.Equal(
            [new(Bank, EntrySide.Debit, 10000), new(wallet, EntrySide.Credit, 10000)],
            entry.Lines.OrderBy(line => line.Id).Select(line => new JournalLine(line.AccountId, line.Side, line.AmountMinor)));
    }

    [Fact(DisplayName = "T002-AC-05: after several entries, every balance equals the one worked out from the entry lines")]
    public async Task Balances_match_the_entry_lines()
    {
        var first = await CreateWalletAsync();
        var second = await CreateWalletAsync();

        await PostAsync(TopUp(first, 10000));
        await PostAsync(TopUp(second, 250));
        await PostAsync([new(first, EntrySide.Debit, 3001), new(second, EntrySide.Credit, 3001)]);
        await PostAsync([new(first, EntrySide.Debit, 500), new(Bank, EntrySide.Credit, 500)]);
        // One account on several lines counts once per line.
        await PostAsync([new(Bank, EntrySide.Debit, 30), new(first, EntrySide.Credit, 10), new(first, EntrySide.Credit, 20)]);

        Assert.Equal(6529, await GetBalanceAsync(first));
        Assert.Equal(3251, await GetBalanceAsync(second));
        Assert.Empty(await app.Database.QueryAsync("""
            SELECT a.Id FROM ledger.Accounts a LEFT JOIN ledger.EntryLines l ON l.AccountId = a.Id
            GROUP BY a.Id, a.Balance
            HAVING a.Balance <> COALESCE(SUM(CASE WHEN a.Kind = l.Side THEN l.AmountMinor ELSE -l.AmountMinor END), 0)
            """));
        await AssertLedgerTotalIsZeroAsync();
    }

    [Fact(DisplayName = "T002-AC-07: entries posted to the same account at the same moment are all counted")]
    public async Task Counts_entries_posted_at_the_same_moment()
    {
        const int entries = 20;
        var wallet = await CreateWalletAsync();
        var bankBefore = await GetBalanceAsync(Bank);

        await Task.WhenAll(Enumerable.Range(0, entries).Select(_ => Task.Run(() => PostAsync(TopUp(wallet, 100)))));

        Assert.Equal(entries * 100, await GetBalanceAsync(wallet));
        Assert.Equal(bankBefore + (entries * 100), await GetBalanceAsync(Bank));
        await AssertLedgerTotalIsZeroAsync();
    }

    [Fact(DisplayName = "T002-AC-08: there is exactly one company bank account, also after a second start")]
    public async Task One_company_bank_account_after_a_second_start()
    {
        const string bankAccounts = "SELECT Id FROM ledger.Accounts WHERE Kind = 1";
        Assert.Equal(["1"], await app.Database.QueryAsync(bankAccounts));

        await using var second = new WalletApp(app.Database.ConnectionString);
        second.CreateClient();

        Assert.Equal(["1"], await app.Database.QueryAsync(bankAccounts));
    }

    [Theory(DisplayName = "T002-AC-09: changing or deleting a saved entry or entry line is refused")]
    [InlineData(typeof(JournalEntry), EntityState.Modified)]
    [InlineData(typeof(JournalEntry), EntityState.Deleted)]
    [InlineData(typeof(EntryLine), EntityState.Modified)]
    [InlineData(typeof(EntryLine), EntityState.Deleted)]
    public async Task Refuses_to_change_history(Type type, EntityState change)
    {
        var transaction = Guid.NewGuid();
        await PostAsync(TopUp(await CreateWalletAsync(), 10000), transaction);
        var before = await app.Database.QueryAsync(EverythingSaved);
        await using var scope = app.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        // Loaded alone: with its lines loaded too, EF Core already refuses to delete the entry by itself.
        var entry = ledger.JournalEntries.Where(e => e.TransactionId == transaction);
        object target = type == typeof(JournalEntry)
            ? await entry.SingleAsync(Cancellation)
            : await entry.SelectMany(e => e.Lines).FirstAsync(Cancellation);
        ledger.Entry(target).State = change;

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ledger.SaveChangesAsync(Cancellation));
        Assert.Contains("never changed or deleted", error.Message);
        error = Assert.Throws<InvalidOperationException>(() => ledger.SaveChanges());
        Assert.Contains("never changed or deleted", error.Message);

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Theory(DisplayName = "T002-AC-09: the database itself refuses to change or delete a saved entry or entry line")]
    [InlineData("update entry")]
    [InlineData("delete entry")]
    [InlineData("update line")]
    [InlineData("delete line")]
    public async Task Database_refuses_to_change_history(string change)
    {
        var transaction = Guid.NewGuid();
        await PostAsync(TopUp(await CreateWalletAsync(), 10000), transaction);
        var before = await app.Database.QueryAsync(EverythingSaved);
        await using var scope = app.CreateScope();
        // These commands go straight to the database, so the check in SaveChanges never sees them.
        var entries = scope.ServiceProvider.GetRequiredService<LedgerDbContext>().JournalEntries.Where(e => e.TransactionId == transaction);
        var lines = entries.SelectMany(e => e.Lines);

        var error = await Assert.ThrowsAsync<SqlException>(() => change switch
        {
            "update entry" => entries.ExecuteUpdateAsync(set => set.SetProperty(e => e.TransactionId, Guid.NewGuid()), Cancellation),
            "delete entry" => entries.ExecuteDeleteAsync(Cancellation),
            "update line" => lines.ExecuteUpdateAsync(set => set.SetProperty(l => l.AmountMinor, 1), Cancellation),
            _ => lines.ExecuteDeleteAsync(Cancellation),
        });

        Assert.Contains("never changed or deleted", error.Message);
        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Fact(DisplayName = "T002-AC-09: a migration script that can run twice also creates the triggers")]
    public async Task Idempotent_script_creates_the_triggers()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var scope = app.CreateScope();
        var script = scope.ServiceProvider.GetRequiredService<LedgerDbContext>().GetService<IMigrator>()
            .GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);

        await using (var connection = new SqlConnection(database.ConnectionString))
        {
            await connection.OpenAsync(Cancellation);
            // "GO" isn't SQL: tools like SSMS use it to split a script into parts.
            foreach (var part in script.ReplaceLineEndings("\n").Split("\nGO\n", StringSplitOptions.RemoveEmptyEntries))
            {
                await using var command = new SqlCommand(part, connection);
                await command.ExecuteNonQueryAsync(Cancellation);
            }
        }

        Assert.Equal(
            ["TR_EntryLines_RefuseChanges", "TR_JournalEntries_RefuseChanges"],
            await database.QueryAsync("SELECT name FROM sys.triggers ORDER BY name"));
    }

    [Fact(DisplayName = "TDR-012: an entry outside a unit of work is refused, because it could be saved only in part")]
    public async Task Refuses_an_entry_outside_a_unit_of_work()
    {
        var wallet = await CreateWalletAsync();
        var before = await app.Database.QueryAsync(EverythingSaved);
        await using var scope = app.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedger>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ledger.PostAsync(Guid.NewGuid(), TopUp(wallet, 10000), Cancellation));

        Assert.Contains("unit of work", error.Message);
        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Fact(DisplayName = "TDR-005: a failure after the entry, in the same unit of work, saves nothing")]
    public async Task Failure_after_the_entry_saves_nothing()
    {
        var wallet = await CreateWalletAsync();
        var before = await app.Database.QueryAsync(EverythingSaved);
        await using var scope = app.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedger>();

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            scope.ServiceProvider.GetRequiredService<UnitOfWork>().ExecuteAsync(async () =>
            {
                await ledger.PostAsync(Guid.NewGuid(), TopUp(wallet, 10000), Cancellation);
                throw new NotSupportedException("The rest of the operation failed.");
            }, Cancellation));

        Assert.Equal(before, await app.Database.QueryAsync(EverythingSaved));
    }

    [Theory(DisplayName = "TDR-005: the database itself refuses bad ledger rows")]
    [InlineData("INSERT ledger.Accounts (Kind, Balance) VALUES (1, 0)", "IX_Accounts_Kind")]
    [InlineData("INSERT ledger.Accounts (Kind, Balance) VALUES (0, 0)", "CK_Accounts_Kind")]
    [InlineData("INSERT ledger.Accounts (Kind, Balance) VALUES (3, 0)", "CK_Accounts_Kind")]
    [InlineData("INSERT ledger.EntryLines (JournalEntryId, AccountId, Side, AmountMinor) VALUES (1, 1, 1, 0)", "CK_EntryLines_AmountMinor")]
    [InlineData("INSERT ledger.EntryLines (JournalEntryId, AccountId, Side, AmountMinor) VALUES (1, 1, 3, 1)", "CK_EntryLines_Side")]
    [InlineData("INSERT ledger.EntryLines (JournalEntryId, AccountId, Side, AmountMinor) VALUES (-1, 1, 1, 1)", "FK_EntryLines_JournalEntries")]
    public async Task Database_refuses_bad_rows(string sql, string constraint)
    {
        var error = await Assert.ThrowsAsync<SqlException>(() => app.Database.QueryAsync(sql));

        Assert.Contains(constraint, error.Message);
    }

    private static JournalLine[] TopUp(long wallet, long amountMinor) =>
        [new(Bank, EntrySide.Debit, amountMinor), new(wallet, EntrySide.Credit, amountMinor)];

    private async Task<long> CreateWalletAsync()
    {
        await using var scope = app.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ILedger>().CreateCustomerAccountAsync(Cancellation);
    }

    private async Task<long> GetBalanceAsync(long account)
    {
        await using var scope = app.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ILedger>().GetBalanceAsync(account, Cancellation)).BalanceMinor;
    }

    private async Task PostAsync(JournalLine[] lines, Guid? transaction = null)
    {
        await using var scope = app.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedger>();
        await scope.ServiceProvider.GetRequiredService<UnitOfWork>().ExecuteAsync(
            () => ledger.PostAsync(transaction ?? Guid.NewGuid(), lines, Cancellation), Cancellation);
    }

    private async Task AssertLedgerTotalIsZeroAsync()
    {
        Assert.Equal(["0"], await app.Database.QueryAsync(DebitsMinusCredits));
        Assert.Equal(["0"], await app.Database.QueryAsync(AssetsMinusLiabilities));
    }
}
