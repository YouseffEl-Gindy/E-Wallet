namespace EWallet.Transactions;

/// <summary>One operation of a customer (BR-03). A rejected request is never saved as one (BR-14).</summary>
internal sealed class Transaction
{
    /// <summary>Made by our code before saving. The ledger's entries and holds point to it (TDR-005).</summary>
    public Guid Id { get; init; }

    /// <summary>The wallet that the operation belongs to. For a transfer, the sender's.</summary>
    public long WalletId { get; init; }

    /// <summary>Only for a transfer.</summary>
    public long? RecipientWalletId { get; init; }

    public TransactionType Type { get; init; }

    public long AmountMinor { get; init; }

    public TransactionStatus Status { get; init; }

    /// <summary>Only for a Failed transaction, and then always.</summary>
    public FailureReason? FailureReason { get; init; }

    /// <summary>Unique per wallet, so the same request never runs twice (TDR-006).</summary>
    public Guid IdempotencyKey { get; init; }

    /// <summary>Which branch made it. Every top-up and withdrawal has one, and a transfer never has.</summary>
    public long? BranchId { get; init; }

    /// <summary>The bank's own name for its request. Empty until the bank gives one.</summary>
    public string? BankReference { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When it became Completed or Failed. Empty while it is Pending.</summary>
    public DateTimeOffset? FinishedAt { get; init; }
}

internal enum TransactionType
{
    TopUp = 1,
    Withdrawal = 2,
    Transfer = 3,
}

internal enum TransactionStatus
{
    Pending = 1,
    Completed = 2,
    Failed = 3,
}

internal enum FailureReason
{
    DeclinedByBank = 1,

    /// <summary>The bank couldn't be reached, also not in the last attempt (TDR-009).</summary>
    BankUnreachable = 2,

    /// <summary>The bank refused our request as invalid, which is a bug on our side (TDR-009).</summary>
    TechnicalError = 3,
}
