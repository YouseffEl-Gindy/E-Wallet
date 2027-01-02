using EWallet.Ledger.Contracts;
using EWallet.Transactions.Contracts;
using EWallet.Wallets.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Transactions;

internal sealed class BankResults(TransactionsDbContext database, IWallets wallets, ILedger ledger, TimeProvider time) : ITransactions
{
    public async Task<BankResultOutcome> ApplyBankResultAsync(
        Guid transactionId, BankResult result, string? bankReference, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A result of the bank is applied only inside a unit of work.");
        }

        var transaction = await database.Transactions.AsNoTracking().SingleOrDefaultAsync(t => t.Id == transactionId, cancellationToken);
        if (transaction is null)
        {
            return BankResultOutcome.UnknownTransaction;
        }

        if (transaction.Status != TransactionStatus.Pending)
        {
            return BankResultOutcome.AlreadyFinished;
        }

        if (transaction.Type != TransactionType.TopUp)
        {
            throw new InvalidOperationException($"The bank's result of a {transaction.Type} can't be applied yet.");
        }

        if (!await FinishAsync(transactionId, result, bankReference, cancellationToken))
        {
            return BankResultOutcome.AlreadyFinished;
        }

        if (result == BankResult.Approved)
        {
            var wallet = await wallets.GetAsync(transaction.WalletId, cancellationToken);
            await ledger.PostAsync(
                transactionId,
                [
                    new(ILedger.CompanyBankAccountId, EntrySide.Debit, transaction.AmountMinor),
                    new(wallet.LedgerAccountId, EntrySide.Credit, transaction.AmountMinor),
                ],
                cancellationToken);
        }

        return BankResultOutcome.Applied;
    }

    // The status is checked and changed in one step, so of two results at the same moment only the first one counts.
    private async Task<bool> FinishAsync(Guid transactionId, BankResult result, string? bankReference, CancellationToken cancellationToken)
    {
        FailureReason? reason = result switch
        {
            BankResult.Approved => null,
            BankResult.Declined => FailureReason.DeclinedByBank,
            BankResult.Unreachable => FailureReason.BankUnreachable,
            BankResult.TechnicalError => FailureReason.TechnicalError,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, "There is no such result."),
        };
        var status = reason is null ? TransactionStatus.Completed : TransactionStatus.Failed;
        var now = time.GetUtcNow();
        return await database.Transactions
            .Where(transaction => transaction.Id == transactionId && transaction.Status == TransactionStatus.Pending)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(transaction => transaction.Status, status)
                    .SetProperty(transaction => transaction.FailureReason, reason)
                    .SetProperty(transaction => transaction.BankReference, transaction => bankReference ?? transaction.BankReference)
                    .SetProperty(transaction => transaction.FinishedAt, now),
                cancellationToken) == 1;
    }
}
