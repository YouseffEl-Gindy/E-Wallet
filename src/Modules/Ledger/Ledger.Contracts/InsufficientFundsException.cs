namespace EWallet.Ledger.Contracts;

/// <summary>A debit or a hold is more than the customer's available balance (BR-12). Nothing was changed for it.</summary>
public sealed class InsufficientFundsException(long accountId)
    : Exception($"The available balance of account {accountId} is too low.");
