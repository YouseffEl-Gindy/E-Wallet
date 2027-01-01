using System.Security.Claims;
using EWallet.Identity.Contracts;
using EWallet.Ledger.Contracts;
using EWallet.Wallets.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Wallets;

/// <summary>In minor units. Held money is still in the balance, but it can't be spent (BR-05).</summary>
internal sealed record WalletResponse(long BalanceMinor, long HeldMinor, long AvailableMinor);

/// <summary>GET /api/wallet. A customer sees the balance of their own wallet.</summary>
internal static class WalletEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/wallet", ShowAsync).RequireAuthorization(policy => policy.RequireRole(RoleNames.Customer));

    private static async Task<IResult> ShowAsync(
        ClaimsPrincipal user, IWallets wallets, ILedger ledger, CancellationToken cancellationToken)
    {
        var wallet = await wallets.FindAsync(user.Identity!.Name!, cancellationToken)
            ?? throw new InvalidOperationException("The logged-in customer has no wallet.");
        var balance = await ledger.GetBalanceAsync(wallet.LedgerAccountId, cancellationToken);
        return TypedResults.Ok(new WalletResponse(balance.BalanceMinor, balance.HeldMinor, balance.AvailableMinor));
    }
}
