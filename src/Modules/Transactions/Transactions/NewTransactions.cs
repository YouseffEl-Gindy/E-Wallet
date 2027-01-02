using EWallet.Shared;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Transactions;

/// <summary>Saves new transactions. The same idempotency key is saved only once per wallet (TDR-006).</summary>
internal sealed class NewTransactions(TransactionsDbContext database, UnitOfWork unitOfWork)
{
    public Task<Transaction?> FindByKeyAsync(long walletId, Guid key, CancellationToken cancellationToken) =>
        database.Transactions.AsNoTracking()
            .SingleOrDefaultAsync(transaction => transaction.WalletId == walletId && transaction.IdempotencyKey == key, cancellationToken);

    /// <summary>Saves the transaction together with everything else that belongs to it, or nothing.</summary>
    /// <param name="transaction">The new one.</param>
    /// <param name="saveTheRest">Runs in the same unit of work, after the transaction is saved.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Accepted, or KeyUsed with the first transaction if the same request was faster.</returns>
    public async Task<OperationResult> SaveAsync(Transaction transaction, Func<Task> saveTheRest, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.ExecuteAsync(async () =>
            {
                // Saved first: the same request at the same moment waits here for the first one, and is then refused by the
                // unique index.
                database.Transactions.Add(transaction);
                await database.SaveChangesAsync(cancellationToken);
                await saveTheRest();
            }, cancellationToken);
            return new(OperationOutcome.Accepted, transaction);
        }
        catch (Exception error) when (error is DbUpdateException or CommitResultUnknownException)
        {
            // Either the unique index refused the key, or the connection broke during the commit and this transaction may be
            // saved. What is saved under the key tells. If that is nothing, the same key can be used again.
            if (await FindByKeyAsync(transaction.WalletId, transaction.IdempotencyKey, cancellationToken) is { } saved)
            {
                return new(saved.Id == transaction.Id ? OperationOutcome.Accepted : OperationOutcome.KeyUsed, saved);
            }

            throw;
        }
    }
}
