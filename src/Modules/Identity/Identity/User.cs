using Microsoft.AspNetCore.Identity;

namespace EWallet.Identity;

/// <summary>Someone who can log in. A customer's user name is the phone number in its standard form (TDR-013).</summary>
internal sealed class User : IdentityUser<long>
{
    /// <summary>14 digits. Every customer has one. Personal data: never write it to a log (TDR-013).</summary>
    public string? NationalId { get; init; }
}

internal static class RoleNames
{
    public const string Customer = "Customer";
}
