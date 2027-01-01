namespace EWallet.Ledger;

/// <summary>Money of a customer, set aside for one Pending transaction (BR-05). It isn't a money movement, so it isn't a journal entry.</summary>
internal sealed class Hold
{
    public long Id { get; init; }

    public long AccountId { get; init; }

    /// <summary>The wallet transaction that it is for. A transaction has at most one hold.</summary>
    public Guid TransactionId { get; init; }

    public long AmountMinor { get; init; }

    public HoldStatus Status { get; init; }
}

internal enum HoldStatus
{
    Active = 1,

    /// <summary>The money left the wallet: the journal entry is posted.</summary>
    Captured = 2,

    /// <summary>The customer can spend the money again.</summary>
    Released = 3,
}
