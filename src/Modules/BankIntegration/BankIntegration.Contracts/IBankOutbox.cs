namespace EWallet.BankIntegration.Contracts;

/// <summary>The queue of requests for the bank (TDR-007). Nothing else may call the bank.</summary>
public interface IBankOutbox
{
    /// <summary>
    /// Adds the request of one transaction. It must run inside a unit of work, together with the transaction itself: either
    /// both are saved, or neither is.
    /// </summary>
    /// <param name="type">What the bank does with the company's account.</param>
    /// <param name="transactionId">The bank knows the request by this ID. A transaction has at most one request.</param>
    /// <param name="amountMinor">In minor units, above 0.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">No unit of work is running.</exception>
    Task AddAsync(BankRequestType type, Guid transactionId, long amountMinor, CancellationToken cancellationToken = default);
}

public enum BankRequestType
{
    /// <summary>Money goes into the company's account: a top-up.</summary>
    Deposit = 1,

    /// <summary>Money leaves the company's account.</summary>
    Withdrawal = 2,
}
