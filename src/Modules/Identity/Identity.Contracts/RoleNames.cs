namespace EWallet.Identity.Contracts;

/// <summary>Every endpoint says which of these roles it allows (TDR-013). Each user has exactly one.</summary>
public static class RoleNames
{
    /// <summary>The user name in the session is the phone number of the wallet, in its standard form.</summary>
    public const string Customer = "Customer";

    /// <summary>The user ID in the session is the ID of the branch.</summary>
    public const string Branch = "Branch";

    public const string Admin = "Admin";
}
