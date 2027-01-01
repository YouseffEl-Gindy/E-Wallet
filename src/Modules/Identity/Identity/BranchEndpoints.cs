using EWallet.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Identity;

/// <summary>The admin's addresses to see, add and disable branches.</summary>
internal static class BranchEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var branches = endpoints.MapGroup("/api/branches").RequireAuthorization(policy => policy.RequireRole(RoleNames.Admin));
        branches.MapGet("", async (Branches service, CancellationToken cancellationToken) =>
            TypedResults.Ok(await service.ListAsync(cancellationToken)));
        branches.MapPost("", AddAsync);
        branches.MapPost("/{code}/disable", DisableAsync);
    }

    private static async Task<IResult> AddAsync(AddBranchRequest request, Branches branches, CancellationToken cancellationToken)
    {
        var errors = request.FindErrors();
        if (errors.Count > 0 || request is not { Code: { } code, Password: { } password })
        {
            return TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);
        }

        return await branches.AddAsync(code, password, cancellationToken)
            ? TypedResults.Ok(new BranchResponse(code, IsDisabled: false))
            : TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "This branch code is already used.",
                extensions: [new("code", "branch_code_used")]);
    }

    private static async Task<IResult> DisableAsync(string code, Branches branches, CancellationToken cancellationToken) =>
        await branches.DisableAsync(code, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();
}
