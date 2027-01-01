namespace EWallet.Transactions;

/// <summary>The limits of one operation: 1 EGP to 50,000 EGP, the same for top-up, withdrawal and transfer (BR-11).</summary>
internal static class AmountLimits
{
    public const long MinMinor = 100;
    public const long MaxMinor = 5_000_000;

    public const string Message = "Enter an amount from 1.00 to 50,000.00 EGP.";

    public static bool Accepts(long? amountMinor) => amountMinor is >= MinMinor and <= MaxMinor;
}
