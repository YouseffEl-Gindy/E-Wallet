using EWallet.Ledger.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Ledger;

internal sealed class LedgerService(LedgerDbContext database, TimeProvider time) : ILedger
{
    public async Task<long> CreateCustomerAccountAsync(CancellationToken cancellationToken)
    {
        var account = new Account { Kind = AccountKind.Liability };
        database.Accounts.Add(account);
        await database.SaveChangesAsync(cancellationToken);
        return account.Id;
    }

    public async Task PostAsync(Guid transactionId, IReadOnlyCollection<JournalLine> lines, CancellationToken cancellationToken)
    {
        RequireUnitOfWork();
        RequireBalanced(lines);

        var changes = lines.GroupBy(line => line.AccountId).ToDictionary(account => account.Key, account => account.Sum(DebitMinusCredit));

        // Every check comes before the first change, so a refused entry leaves nothing behind.
        foreach (var account in await LockAccountsAsync(changes.Keys, cancellationToken))
        {
            RequireAvailable(account, changes[account.Id]);
        }

        foreach (var (accountId, debitMinusCredit) in changes)
        {
            await ChangeBalanceAsync(accountId, debitMinusCredit, cancellationToken);
        }

        database.JournalEntries.Add(new JournalEntry
        {
            TransactionId = transactionId,
            PostedAt = time.GetUtcNow(),
            Lines = [.. lines.Select(line => new EntryLine { AccountId = line.AccountId, Side = line.Side, AmountMinor = line.AmountMinor })],
        });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task PlaceHoldAsync(Guid transactionId, long accountId, long amountMinor, CancellationToken cancellationToken)
    {
        RequireUnitOfWork();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);

        var account = (await LockAccountsAsync([accountId], cancellationToken)).Single();
        if (account.Kind != AccountKind.Liability)
        {
            throw new InvalidOperationException($"The ledger's account {accountId} isn't a customer's, so it can't have a hold.");
        }

        if (await database.Holds.AnyAsync(hold => hold.TransactionId == transactionId, cancellationToken))
        {
            throw new InvalidOperationException($"The transaction {transactionId} already has a hold.");
        }

        RequireAvailable(account, amountMinor);

        await ChangeHeldAmountAsync(accountId, amountMinor, cancellationToken);
        database.Holds.Add(new Hold { AccountId = accountId, TransactionId = transactionId, AmountMinor = amountMinor, Status = HoldStatus.Active });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task CaptureHoldAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        RequireUnitOfWork();
        var hold = await CloseHoldAsync(transactionId, HoldStatus.Captured, cancellationToken);

        // Both accounts are locked before the wallet changes. Otherwise this would hold the wallet and wait for the
        // bank account, while a top-up does the opposite (TDR-006).
        await LockAccountsAsync([ILedger.CompanyBankAccountId, hold.AccountId], cancellationToken);
        await ChangeHeldAmountAsync(hold.AccountId, -hold.AmountMinor, cancellationToken);
        await PostAsync(
            transactionId,
            [new(hold.AccountId, EntrySide.Debit, hold.AmountMinor), new(ILedger.CompanyBankAccountId, EntrySide.Credit, hold.AmountMinor)],
            cancellationToken);
    }

    public async Task ReleaseHoldAsync(Guid transactionId, CancellationToken cancellationToken)
    {
        RequireUnitOfWork();
        var hold = await CloseHoldAsync(transactionId, HoldStatus.Released, cancellationToken);
        await ChangeHeldAmountAsync(hold.AccountId, -hold.AmountMinor, cancellationToken);
    }

    public async Task<AccountBalance> GetBalanceAsync(long accountId, CancellationToken cancellationToken) =>
        await database.Accounts.Where(account => account.Id == accountId)
            .Select(account => new AccountBalance(account.Balance, account.HeldAmount)).SingleOrDefaultAsync(cancellationToken)
        ?? throw UnknownAccount(accountId);

    private void RequireUnitOfWork()
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Money is moved and held only inside a unit of work.");
        }
    }

    private static void RequireAvailable(Account account, long amountMinor)
    {
        if (!account.Covers(amountMinor))
        {
            throw new InsufficientFundsException(account.Id);
        }
    }

    private static void RequireBalanced(IReadOnlyCollection<JournalLine> lines)
    {
        if (lines.Count == 0 || lines.Any(line => line.AmountMinor <= 0))
        {
            throw new ArgumentException("A journal entry needs lines, each with an amount above 0.", nameof(lines));
        }

        if (lines.Sum(DebitMinusCredit) != 0)
        {
            throw new ArgumentException("The debits and credits of a journal entry must be equal.", nameof(lines));
        }
    }

    private static long DebitMinusCredit(JournalLine line) =>
        line.Side == EntrySide.Debit ? line.AmountMinor : -line.AmountMinor;

    /// <summary>
    /// Locks the accounts until the unit of work ends, so nobody else can change what is checked here. One by one and
    /// lowest ID first: two operations then never wait for each other forever (TDR-006).
    /// </summary>
    private async Task<List<Account>> LockAccountsAsync(IEnumerable<long> accountIds, CancellationToken cancellationToken)
    {
        var accounts = new List<Account>();
        foreach (var accountId in accountIds.Order())
        {
            accounts.Add(
                await database.Accounts.FromSql($"SELECT * FROM [ledger].[Accounts] WITH (UPDLOCK) WHERE [Id] = {accountId}")
                    .AsNoTracking().SingleOrDefaultAsync(cancellationToken)
                ?? throw UnknownAccount(accountId));
        }

        return accounts;
    }

    private Task ChangeBalanceAsync(long accountId, long debitMinusCredit, CancellationToken cancellationToken) =>
        database.Accounts.Where(account => account.Id == accountId).ExecuteUpdateAsync(
            update => update.SetProperty(
                account => account.Balance,
                account => account.Kind == AccountKind.Asset ? account.Balance + debitMinusCredit : account.Balance - debitMinusCredit),
            cancellationToken);

    private Task ChangeHeldAmountAsync(long accountId, long change, CancellationToken cancellationToken) =>
        database.Accounts.Where(account => account.Id == accountId).ExecuteUpdateAsync(
            update => update.SetProperty(account => account.HeldAmount, account => account.HeldAmount + change), cancellationToken);

    // The status is checked and changed in one step, so of two callers at the same moment only the first one closes it.
    private async Task<Hold> CloseHoldAsync(Guid transactionId, HoldStatus status, CancellationToken cancellationToken)
    {
        var holds = database.Holds.Where(hold => hold.TransactionId == transactionId);
        var closed = await holds.Where(hold => hold.Status == HoldStatus.Active)
            .ExecuteUpdateAsync(update => update.SetProperty(hold => hold.Status, status), cancellationToken);

        return closed == 1
            ? await holds.AsNoTracking().SingleAsync(cancellationToken)
            : throw new InvalidOperationException($"The transaction {transactionId} has no active hold.");
    }

    private static InvalidOperationException UnknownAccount(long accountId) => new($"The ledger has no account {accountId}.");
}
