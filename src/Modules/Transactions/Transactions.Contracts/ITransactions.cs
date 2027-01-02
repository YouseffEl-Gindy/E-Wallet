namespace EWallet.Transactions.Contracts;

/// <summary>What other modules may do with the customers' transactions.</summary>
public interface ITransactions
{
    /// <summary>
    /// The one path for every final result of the bank, whoever brings it (TDR-009 §6). It only changes a transaction that is
    /// still Pending, and saves the new status together with the money. It must run inside a unit of work, with whatever else
    /// the caller saves.
    /// </summary>
    /// <param name="transactionId">The reference of the request at the bank.</param>
    /// <param name="result">How it ended.</param>
    /// <param name="bankReference">The bank's own name for the request, or null if the bank never gave one. At most 100 characters:
    /// the database refuses a longer one, and then the result isn't applied.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">
    /// No unit of work is running, or the transaction is a Pending withdrawal, which comes with T016.
    /// </exception>
    Task<BankResultOutcome> ApplyBankResultAsync(
        Guid transactionId, BankResult result, string? bankReference, CancellationToken cancellationToken = default);
}

public enum BankResult
{
    Approved,

    /// <summary>The bank itself said no.</summary>
    Declined,

    /// <summary>There was no answer, also not in the last attempt (TDR-009).</summary>
    Unreachable,

    /// <summary>The bank refused our request as invalid, which is a bug on our side (TDR-009).</summary>
    TechnicalError,
}

public enum BankResultOutcome
{
    /// <summary>The transaction was Pending, and is finished now.</summary>
    Applied,

    /// <summary>It was finished before, so nothing changed (BR-13).</summary>
    AlreadyFinished,

    /// <summary>There is no such transaction.</summary>
    UnknownTransaction,
}
