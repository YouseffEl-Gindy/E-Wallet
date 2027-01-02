using EWallet.BankIntegration.Contracts;

namespace EWallet.BankIntegration;

/// <summary>One request for the bank, saved together with its transaction (TDR-007).</summary>
internal sealed class OutboxMessage
{
    public long Id { get; init; }

    /// <summary>The bank gets it as the reference, and recognizes a repeated request by it.</summary>
    public Guid TransactionId { get; init; }

    public BankRequestType Type { get; init; }

    public long AmountMinor { get; init; }

    public OutboxStatus Status { get; init; } = OutboxStatus.Pending;

    /// <summary>How many times it was sent, also without an answer.</summary>
    public int Attempts { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset NextAttemptAt { get; init; }

    /// <summary>Of the last attempt that failed.</summary>
    public string? LastError { get; init; }

    /// <summary>When the bank answered. Only for a Sent message, and then always.</summary>
    public DateTimeOffset? SentAt { get; init; }
}

internal enum OutboxStatus
{
    Pending = 1,

    /// <summary>The bank has answered Approved, Pending or Failed.</summary>
    Sent = 2,

    /// <summary>Given up after the last attempt.</summary>
    Abandoned = 3,
}
