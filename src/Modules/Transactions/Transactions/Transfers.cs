using EWallet.Ledger.Contracts;
using EWallet.Shared;
using EWallet.Wallets.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Transactions;

internal enum TransferOutcome
{
    Completed,
    KeyUsed,
    InvalidInput,
    WalletNotFound,
    ToSelf,
    InsufficientFunds,
}

/// <param name="Outcome">What happened.</param>
/// <param name="Transaction">The new transaction, or for a used key the first one with that key. Otherwise null.</param>
internal sealed record TransferResult(TransferOutcome Outcome, Transaction? Transaction = null);

/// <summary>Sends money from one wallet to another (PRD-004). It needs no bank, so it is completed at once.</summary>
internal sealed class Transfers(
    TransactionsDbContext database, IWallets wallets, ILedger ledger, UnitOfWork unitOfWork, TimeProvider time)
{
    /// <summary>Checks everything in the order of PRD-004 §3, then moves the money and saves the transaction together, or nothing.</summary>
    /// <param name="senderPhone">Of the logged-in customer, in its standard form.</param>
    /// <param name="key">The idempotency key of this request.</param>
    /// <param name="request">As the customer sent it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TransferResult> SendAsync(
        string senderPhone, Guid key, TransferRequest request, CancellationToken cancellationToken)
    {
        var sender = await wallets.FindAsync(senderPhone, cancellationToken)
            ?? throw new InvalidOperationException("The logged-in customer has no wallet.");
        if (await FindByKeyAsync(sender.Id, key, cancellationToken) is { } first)
        {
            return new(TransferOutcome.KeyUsed, first);
        }

        if (PhoneNumber.Normalize(request.PhoneNumber) is not { } recipientPhone)
        {
            return new(TransferOutcome.InvalidInput);
        }

        if (await wallets.FindAsync(recipientPhone, cancellationToken) is not { } recipient)
        {
            return new(TransferOutcome.WalletNotFound);
        }

        if (recipient.Id == sender.Id)
        {
            return new(TransferOutcome.ToSelf);
        }

        return request.AmountMinor is { } amountMinor && AmountLimits.Accepts(amountMinor)
            ? await MoveAsync(sender, recipient, amountMinor, key, cancellationToken)
            : new(TransferOutcome.InvalidInput);
    }

    private async Task<TransferResult> MoveAsync(
        WalletInfo sender, WalletInfo recipient, long amountMinor, Guid key, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            WalletId = sender.Id,
            RecipientWalletId = recipient.Id,
            Type = TransactionType.Transfer,
            AmountMinor = amountMinor,
            Status = TransactionStatus.Completed,
            IdempotencyKey = key,
            CreatedAt = now,
            FinishedAt = now,
        };
        try
        {
            await unitOfWork.ExecuteAsync(async () =>
            {
                // Saved before the money moves: the same request at the same moment waits here for the first one, and is
                // then refused by the unique index.
                database.Transactions.Add(transaction);
                await database.SaveChangesAsync(cancellationToken);
                await ledger.PostAsync(
                    transaction.Id,
                    [new(sender.LedgerAccountId, EntrySide.Debit, amountMinor), new(recipient.LedgerAccountId, EntrySide.Credit, amountMinor)],
                    cancellationToken);
            }, cancellationToken);
            return new(TransferOutcome.Completed, transaction);
        }
        catch (InsufficientFundsException)
        {
            return new(TransferOutcome.InsufficientFunds);
        }
        catch (Exception error) when (error is DbUpdateException or CommitResultUnknownException)
        {
            // Either the unique index refused the key, or the connection broke during the commit and this transfer may be
            // saved. What is saved under the key tells. If that is nothing, the same key can be used again.
            if (await FindByKeyAsync(sender.Id, key, cancellationToken) is { } saved)
            {
                return new(saved.Id == transaction.Id ? TransferOutcome.Completed : TransferOutcome.KeyUsed, saved);
            }

            throw;
        }
    }

    private Task<Transaction?> FindByKeyAsync(long walletId, Guid key, CancellationToken cancellationToken) =>
        database.Transactions.AsNoTracking()
            .SingleOrDefaultAsync(transaction => transaction.WalletId == walletId && transaction.IdempotencyKey == key, cancellationToken);
}
