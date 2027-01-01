using EWallet.Identity.Contracts;
using EWallet.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

internal sealed record CustomerLookupRequest(string? PhoneNumber);

/// <summary>A class and not a record, so the national ID number is never printed by accident (TDR-013).</summary>
internal sealed class CustomerLookupResponse
{
    public required string NationalId { get; init; }
}

/// <summary>
/// POST /api/branch/customer-lookup. A branch compares the national ID number with the customer's card (PRD-003 §2). The
/// phone number is in the body and not in the address, so it isn't written to web server logs.
/// </summary>
internal static class CustomerLookupEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/branch/customer-lookup", LookupAsync)
            .RequireAuthorization(policy => policy.RequireRole(RoleNames.Branch));

    private static async Task<IResult> LookupAsync(
        CustomerLookupRequest request, IdentityDbContext database, CancellationToken cancellationToken)
    {
        if (PhoneNumber.Normalize(request.PhoneNumber) is not { } phoneNumber)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["phoneNumber"] = [PhoneNumber.WrongNumberMessage] },
                extensions: [new("code", "invalid_input")]);
        }

        // Every customer has a national ID number and a wallet, created together at the sign-up.
        var nationalId = await database.Users.Where(user => user.NormalizedUserName == phoneNumber)
            .Select(user => user.NationalId).SingleOrDefaultAsync(cancellationToken);
        return nationalId is null
            ? TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "There is no wallet with this phone number.",
                extensions: [new("code", "wallet_not_found")])
            : TypedResults.Ok(new CustomerLookupResponse { NationalId = nationalId });
    }
}
