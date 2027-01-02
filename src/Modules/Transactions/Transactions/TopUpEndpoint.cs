using System.Security.Claims;
using EWallet.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Transactions;

/// <summary>POST /api/top-ups. A branch puts a customer's cash in the wallet on a phone number (PRD-002).</summary>
internal static class TopUpEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/top-ups", StartAsync).RequireAuthorization(policy => policy.RequireRole(RoleNames.Branch));

    private static async Task<IResult> StartAsync(
        TopUpRequest request,
        [FromHeader(Name = OperationAnswers.KeyHeader)] string? idempotencyKey,
        ClaimsPrincipal user,
        TopUps topUps,
        CancellationToken cancellationToken) =>
        Guid.TryParse(idempotencyKey, out var key)
            ? OperationAnswers.Describe(
                await topUps.StartAsync(user.GetBranchId(), key, request, cancellationToken), StatusCodes.Status202Accepted, request.FindErrors())
            : OperationAnswers.WrongKey();
}
