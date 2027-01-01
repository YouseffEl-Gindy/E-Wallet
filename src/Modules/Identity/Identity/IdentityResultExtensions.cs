using Microsoft.AspNetCore.Identity;

namespace EWallet.Identity;

internal static class IdentityResultExtensions
{
    /// <summary>ASP.NET Core Identity returns its errors. Inside a unit of work they must be thrown, so that nothing is saved.</summary>
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"The user wasn't saved: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }
}
