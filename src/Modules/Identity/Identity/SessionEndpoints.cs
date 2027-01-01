using System.Security.Claims;
using EWallet.Identity.Contracts;
using EWallet.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Identity;

/// <summary>Who is logged in. The user name is a customer's phone number, a branch's code, or the admin's user name.</summary>
internal sealed record MeResponse(string? UserName, string? Role);

/// <summary>POST /api/login for customers, POST /api/staff/login for branches and admins, POST /api/logout, and GET /api/me. The session is a cookie (TDR-013).</summary>
internal static class SessionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/login", LoginAsync).AllowAnonymous();
        endpoints.MapPost("/api/staff/login", StaffLoginAsync).AllowAnonymous();
        endpoints.MapPost("/api/logout", LogoutAsync);
        endpoints.MapGet("/api/me", (ClaimsPrincipal user) =>
            TypedResults.Ok(new MeResponse(user.Identity?.Name, user.FindFirstValue(ClaimTypes.Role))));
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, Sessions sessions, CancellationToken cancellationToken)
    {
        var errors = request.FindErrors();
        if (errors.Count > 0
            || PhoneNumber.Normalize(request.PhoneNumber) is not { } phoneNumber
            || request.Password is not { } password)
        {
            return TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);
        }

        return Answer(
            await sessions.LogInAsync(phoneNumber, password, [RoleNames.Customer], cancellationToken),
            "The phone number or the password is wrong.");
    }

    private static async Task<IResult> StaffLoginAsync(StaffLoginRequest request, Sessions sessions, CancellationToken cancellationToken)
    {
        var errors = request.FindErrors();
        if (errors.Count > 0 || request is not { UserName: { } userName, Password: { } password })
        {
            return TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);
        }

        return Answer(
            await sessions.LogInAsync(userName, password, [RoleNames.Branch, RoleNames.Admin], cancellationToken),
            "The branch code, the user name or the password is wrong.");
    }

    private static async Task<IResult> LogoutAsync(ClaimsPrincipal user, Sessions sessions)
    {
        await sessions.LogOutAsync(user.Identity!.Name!);
        return TypedResults.NoContent();
    }

    private static IResult Answer(LogInResult result, string wrongCredentials) => result switch
    {
        LogInResult.LoggedIn => TypedResults.NoContent(),
        LogInResult.Locked => Refused("account_locked", "Too many wrong passwords. Try again later."),
        LogInResult.BranchDisabled => Refused("branch_disabled", "This branch is disabled. Contact the admin."),
        _ => Refused("wrong_credentials", wrongCredentials),
    };

    private static IResult Refused(string code, string title) =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: title, extensions: [new("code", code)]);
}
