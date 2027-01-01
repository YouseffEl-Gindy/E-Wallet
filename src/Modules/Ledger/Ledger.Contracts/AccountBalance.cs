namespace EWallet.Ledger.Contracts;

/// <summary>An account's money in minor units. Held money is still in the balance, but it can't be spent (BR-05).</summary>
public sealed record AccountBalance(long BalanceMinor, long HeldMinor)
{
    public long AvailableMinor => BalanceMinor - HeldMinor;
}
