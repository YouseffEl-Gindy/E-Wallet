namespace EWallet.Identity;

/// <summary>A company branch. Its code and password are those of the user with the same ID, which is its login (TDR-013).</summary>
internal sealed class Branch
{
    public long Id { get; init; }

    public bool IsDisabled { get; set; }
}
