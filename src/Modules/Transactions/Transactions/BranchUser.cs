using System.Globalization;
using System.Security.Claims;

namespace EWallet.Transactions;

internal static class BranchUser
{
    /// <summary>Only for a logged-in branch: the user ID in its session is the ID of the branch.</summary>
    public static long GetBranchId(this ClaimsPrincipal user) =>
        long.Parse(user.FindFirst(ClaimTypes.NameIdentifier)!.Value, CultureInfo.InvariantCulture);
}
