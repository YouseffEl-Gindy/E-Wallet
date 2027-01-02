namespace EWallet.Transactions;

internal enum OperationOutcome
{
    /// <summary>The transaction is saved: Completed at once, or Pending until the bank answers.</summary>
    Accepted,
    KeyUsed,
    InvalidInput,
    WalletNotFound,
    ToSelf,
    InsufficientFunds,
}

/// <param name="Outcome">What happened.</param>
/// <param name="Transaction">The new transaction, or for a used key the first one with that key. Otherwise null.</param>
internal sealed record OperationResult(OperationOutcome Outcome, Transaction? Transaction = null);
