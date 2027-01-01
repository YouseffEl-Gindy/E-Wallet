using System.Security.Claims;
using EWallet.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Identity;

/// <summary>Who is logged in. A customer's user name is the phone number.</summary>
internal sealed record MeResponse(string? UserName, string? Role);

/// <summary>POST /api/login for customers, POST /api/logout, and GET /api/me. The session is a cookie (TDR-013).</summary>
internal static class SessionEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/login", LoginAsync).AllowAnonymous();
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

        return await sessions.LogInAsync(phoneNumber, password, cancellationToken) switch
        {
            { Succeeded: true } => TypedResults.NoContent(),
            { IsLockedOut: true } => Refused("account_locked", "Too many wrong passwords. Try again later."),
            // The same answer for an unknown phone number.
            _ => Refused("wrong_credentials", "The phone number or the password is wrong."),
        };
    }

    private static async Task<IResult> LogoutAsync(ClaimsPrincipal user, Sessions sessions)
    {
        await sessions.LogOutAsync(user.Identity!.Name!);
        return TypedResults.NoContent();
    }

    private static IResult Refused(string code, string title) =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: title, extensions: [new("code", code)]);
}
