using EWallet.Ledger.Contracts;
using EWallet.Shared;
using EWallet.Wallets.Contracts;

namespace EWallet.Transactions;

/// <summary>Sends money from one wallet to another (PRD-004). It needs no bank, so it is completed at once.</summary>
internal sealed class Transfers(NewTransactions newTransactions, IWallets wallets, ILedger ledger, TimeProvider time)
{
    /// <summary>Checks everything in the order of PRD-004 §3, then moves the money and saves the transaction together, or nothing.</summary>
    /// <param name="senderPhone">Of the logged-in customer, in its standard form.</param>
    /// <param name="key">The idempotency key of this request.</param>
    /// <param name="request">As the customer sent it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<OperationResult> SendAsync(
        string senderPhone, Guid key, TransferRequest request, CancellationToken cancellationToken)
    {
        var sender = await wallets.FindAsync(senderPhone, cancellationToken)
            ?? throw new InvalidOperationException("The logged-in customer has no wallet.");
        if (await newTransactions.FindByKeyAsync(sender.Id, key, cancellationToken) is { } first)
        {
            return new(OperationOutcome.KeyUsed, first);
        }

        if (PhoneNumber.Normalize(request.PhoneNumber) is not { } recipientPhone)
        {
            return new(OperationOutcome.InvalidInput);
        }

        if (await wallets.FindAsync(recipientPhone, cancellationToken) is not { } recipient)
        {
            return new(OperationOutcome.WalletNotFound);
        }

        if (recipient.Id == sender.Id)
        {
            return new(OperationOutcome.ToSelf);
        }

        return request.AmountMinor is { } amountMinor && AmountLimits.Accepts(amountMinor)
            ? await MoveAsync(sender, recipient, amountMinor, key, cancellationToken)
            : new(OperationOutcome.InvalidInput);
    }

    private async Task<OperationResult> MoveAsync(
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
            return await newTransactions.SaveAsync(
                transaction,
                () => ledger.PostAsync(
                    transaction.Id,
                    [new(sender.LedgerAccountId, EntrySide.Debit, amountMinor), new(recipient.LedgerAccountId, EntrySide.Credit, amountMinor)],
                    cancellationToken),
                cancellationToken);
        }
        catch (InsufficientFundsException)
        {
            return new(OperationOutcome.InsufficientFunds);
        }
    }
}
