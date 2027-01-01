using Microsoft.AspNetCore.Identity;

namespace EWallet.Identity;

/// <summary>Someone who can log in. The user name of a customer is the phone number in its standard
/// form, and that of a branch is its code (TDR-013).</summary>
internal sealed class User : IdentityUser<long>
{
    /// <summary>14 digits. Every customer has one. Personal data: never write it to a log (TDR-013).</summary>
    public string? NationalId { get; init; }
}

internal static class RoleNames
{
    public const string Customer = "Customer";
    public const string Branch = "Branch";
    public const string Admin = "Admin";
}
