namespace EWallet.Ledger;

internal sealed class Account
{
    public long Id { get; init; }

    public AccountKind Kind { get; init; }

    /// <summary>In minor units. Changed only together with a journal entry, in the same database transaction.</summary>
    public long Balance { get; init; }

    /// <summary>In minor units. The part of the balance that active holds set aside, changed together with them.</summary>
    public long HeldAmount { get; init; }

    /// <summary>Whether this much can be taken out. Only a customer is limited to the available balance (BR-12).</summary>
    public bool Covers(long amountMinor) => Kind == AccountKind.Asset || amountMinor <= Balance - HeldAmount;
}

internal enum AccountKind
{
    /// <summary>What the company owns: its bank account. Balance = debits − credits.</summary>
    Asset = 1,

    /// <summary>What the company owes: a customer's wallet. Balance = credits − debits.</summary>
    Liability = 2,
}
