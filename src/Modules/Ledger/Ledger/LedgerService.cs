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
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A journal entry must be posted inside a unit of work.");
        }

        RequireBalanced(lines);

        // The accounts come before the entry, one by one and lowest ID first, so that two entries posted at the same
        // moment lock them in the same order and never wait for each other forever (TDR-006).
        foreach (var account in lines.GroupBy(line => line.AccountId).OrderBy(account => account.Key))
        {
            await ChangeBalanceAsync(account.Key, account.Sum(DebitMinusCredit), cancellationToken);
        }

        database.JournalEntries.Add(new JournalEntry
        {
            TransactionId = transactionId,
            PostedAt = time.GetUtcNow(),
            Lines = [.. lines.Select(line => new EntryLine { AccountId = line.AccountId, Side = line.Side, AmountMinor = line.AmountMinor })],
        });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<long> GetBalanceAsync(long accountId, CancellationToken cancellationToken) =>
        await database.Accounts.Where(account => account.Id == accountId)
            .Select(account => (long?)account.Balance).SingleOrDefaultAsync(cancellationToken)
        ?? throw UnknownAccount(accountId);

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

    // The database adds to the current balance itself, so two entries at the same moment are both counted.
    private async Task ChangeBalanceAsync(long accountId, long debitMinusCredit, CancellationToken cancellationToken)
    {
        var changed = await database.Accounts.Where(account => account.Id == accountId).ExecuteUpdateAsync(
            update => update.SetProperty(
                account => account.Balance,
                account => account.Kind == AccountKind.Asset ? account.Balance + debitMinusCredit : account.Balance - debitMinusCredit),
            cancellationToken);

        if (changed == 0)
        {
            throw UnknownAccount(accountId);
        }
    }

    private static InvalidOperationException UnknownAccount(long accountId) => new($"The ledger has no account {accountId}.");
}
