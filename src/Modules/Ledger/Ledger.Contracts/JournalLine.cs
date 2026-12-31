namespace EWallet.Ledger.Contracts;

/// <summary>One side of a money movement. The amount is in minor units (TDR-004) and always above 0.</summary>
public sealed record JournalLine(long AccountId, EntrySide Side, long AmountMinor);

public enum EntrySide
{
    Debit = 1,
    Credit = 2,
}
