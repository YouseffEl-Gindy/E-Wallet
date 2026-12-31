using EWallet.Ledger.Contracts;

namespace EWallet.Ledger;

/// <summary>One money movement. It is never changed or deleted: a correction is a new entry (BR-07).</summary>
internal sealed class JournalEntry
{
    public long Id { get; init; }

    /// <summary>The wallet transaction that caused it. One transaction can have several entries, after a correction.</summary>
    public Guid TransactionId { get; init; }

    public DateTimeOffset PostedAt { get; init; }

    public List<EntryLine> Lines { get; init; } = [];
}

internal sealed class EntryLine
{
    public long Id { get; init; }

    public long JournalEntryId { get; init; }

    public long AccountId { get; init; }

    public EntrySide Side { get; init; }

    public long AmountMinor { get; init; }
}
