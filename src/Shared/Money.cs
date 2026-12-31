namespace EWallet.Shared;

/// <summary>An amount in EGP, kept as a whole number of piasters (TDR-004). 10005 is shown as "100.05".</summary>
public readonly record struct Money(long AmountMinor)
{
    // The sign is written separately, because -5 has 0 pounds and 0 has no sign.
    public override string ToString() =>
        $"{(AmountMinor < 0 ? "-" : "")}{Math.Abs(AmountMinor / 100)}.{Math.Abs(AmountMinor % 100):00}";
}
