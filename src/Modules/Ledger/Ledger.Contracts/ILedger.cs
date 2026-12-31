namespace EWallet.Ledger.Contracts;

/// <summary>The double-entry ledger, the system of record for every money movement (TDR-005).</summary>
public interface ILedger
{
    /// <summary>The company's single bank account. It exists from the first start of the app.</summary>
    const long CompanyBankAccountId = 1;

    /// <summary>Creates an empty customer wallet account and returns its ID.</summary>
    Task<long> CreateCustomerAccountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Records one money movement and updates the account balances. It must run inside a unit of work, together
    /// with whatever else the operation saves. If it throws, let the whole unit of work fail.
    /// </summary>
    /// <exception cref="ArgumentException">The debits and credits differ, or an amount isn't above 0.</exception>
    /// <exception cref="InvalidOperationException">There is no such account, or no unit of work is running.</exception>
    Task PostAsync(Guid transactionId, IReadOnlyCollection<JournalLine> lines, CancellationToken cancellationToken = default);

    /// <summary>The account's balance in minor units, including money that is held.</summary>
    /// <exception cref="InvalidOperationException">There is no such account.</exception>
    Task<long> GetBalanceAsync(long accountId, CancellationToken cancellationToken = default);
}
