namespace EWallet.Wallets;

internal sealed class Wallet
{
    public long Id { get; init; }

    /// <summary>In its standard form, 01XXXXXXXXX.</summary>
    public required string PhoneNumber { get; init; }

    /// <summary>The wallet's money is in this account of the Ledger module.</summary>
    public long LedgerAccountId { get; init; }
}
