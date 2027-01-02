using System.Security.Claims;
using EWallet.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Transactions;

/// <summary>POST /api/transfers. A customer sends money from their own wallet to another phone number (PRD-004).</summary>
internal static class TransferEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/transfers", SendAsync).RequireAuthorization(policy => policy.RequireRole(RoleNames.Customer));

    private static async Task<IResult> SendAsync(
        TransferRequest request,
        [FromHeader(Name = OperationAnswers.KeyHeader)] string? idempotencyKey,
        ClaimsPrincipal user,
        Transfers transfers,
        CancellationToken cancellationToken) =>
        Guid.TryParse(idempotencyKey, out var key)
            ? OperationAnswers.Describe(
                await transfers.SendAsync(user.Identity!.Name!, key, request, cancellationToken), StatusCodes.Status200OK, request.FindErrors())
            : OperationAnswers.WrongKey();
}
