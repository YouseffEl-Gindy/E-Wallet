using EWallet.BankIntegration.Contracts;
using EWallet.Shared;
using EWallet.Wallets.Contracts;

namespace EWallet.Transactions;

/// <summary>Starts top-ups (PRD-002). The money reaches the wallet only when the bank approves, in <see cref="BankResults"/>.</summary>
internal sealed class TopUps(NewTransactions newTransactions, IWallets wallets, IBankOutbox outbox, TimeProvider time)
{
    /// <summary>Checks everything, then saves the Pending transaction together with the request for the bank, or nothing.</summary>
    /// <param name="branchId">The logged-in branch.</param>
    /// <param name="key">The idempotency key of this request.</param>
    /// <param name="request">As the branch sent it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<OperationResult> StartAsync(long branchId, Guid key, TopUpRequest request, CancellationToken cancellationToken)
    {
        if (PhoneNumber.Normalize(request.PhoneNumber) is not { } phoneNumber)
        {
            return new(OperationOutcome.InvalidInput);
        }

        // The key is unique per wallet, so the wallet comes first.
        if (await wallets.FindAsync(phoneNumber, cancellationToken) is not { } wallet)
        {
            return new(OperationOutcome.WalletNotFound);
        }

        if (await newTransactions.FindByKeyAsync(wallet.Id, key, cancellationToken) is { } first)
        {
            return new(OperationOutcome.KeyUsed, first);
        }

        if (request.AmountMinor is not { } amountMinor || !AmountLimits.Accepts(amountMinor))
        {
            return new(OperationOutcome.InvalidInput);
        }

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            WalletId = wallet.Id,
            Type = TransactionType.TopUp,
            AmountMinor = amountMinor,
            Status = TransactionStatus.Pending,
            IdempotencyKey = key,
            BranchId = branchId,
            CreatedAt = time.GetUtcNow(),
        };
        return await newTransactions.SaveAsync(
            transaction, () => outbox.AddAsync(BankRequestType.Deposit, transaction.Id, amountMinor, cancellationToken), cancellationToken);
    }
}
