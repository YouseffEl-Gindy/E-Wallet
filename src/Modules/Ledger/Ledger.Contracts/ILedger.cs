namespace EWallet.Ledger.Contracts;

/// <summary>
/// The double-entry ledger, the system of record for every money movement (TDR-005). Everything that moves or holds
/// money must run inside a unit of work, together with whatever else the operation saves. If it throws, let the whole
/// unit of work fail.
/// </summary>
public interface ILedger
{
    /// <summary>The company's single bank account. It exists from the first start of the app.</summary>
    const long CompanyBankAccountId = 1;

    /// <summary>Creates an empty customer wallet account and returns its ID.</summary>
    Task<long> CreateCustomerAccountAsync(CancellationToken cancellationToken = default);

    /// <summary>Records one money movement and updates the account balances.</summary>
    /// <exception cref="ArgumentException">The debits and credits differ, or an amount isn't above 0.</exception>
    /// <exception cref="InsufficientFundsException">It takes more from a customer than the available balance.</exception>
    /// <exception cref="InvalidOperationException">There is no such account, or no unit of work is running.</exception>
    Task PostAsync(Guid transactionId, IReadOnlyCollection<JournalLine> lines, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets money of a customer aside for a Pending transaction: it stays in the balance, but it can't be spent.
    /// A transaction has at most one hold, also after that hold is closed.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The amount isn't above 0.</exception>
    /// <exception cref="InsufficientFundsException">The amount is more than the available balance.</exception>
    /// <exception cref="InvalidOperationException">
    /// There is no such customer account, the transaction already has a hold, or no unit of work is running.
    /// </exception>
    Task PlaceHoldAsync(Guid transactionId, long accountId, long amountMinor, CancellationToken cancellationToken = default);

    /// <summary>
    /// The held money leaves the wallet and the company's bank account: closes the transaction's hold and posts the
    /// journal entry of the withdrawal.
    /// </summary>
    /// <exception cref="InvalidOperationException">The transaction has no active hold, or no unit of work is running.</exception>
    Task CaptureHoldAsync(Guid transactionId, CancellationToken cancellationToken = default);

    /// <summary>The held money can be spent again: closes the transaction's hold and posts nothing.</summary>
    /// <exception cref="InvalidOperationException">The transaction has no active hold, or no unit of work is running.</exception>
    Task ReleaseHoldAsync(Guid transactionId, CancellationToken cancellationToken = default);

    /// <summary>The account's balance, and how much of it is held and available.</summary>
    /// <exception cref="InvalidOperationException">There is no such account.</exception>
    Task<AccountBalance> GetBalanceAsync(long accountId, CancellationToken cancellationToken = default);
}
