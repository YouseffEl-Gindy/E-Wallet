using Microsoft.AspNetCore.Antiforgery;

namespace EWallet.Host;

internal sealed record AntiforgeryResponse(string? Token);

/// <summary>
/// Stops request forgery (TDR-018). Every request that changes something must carry the token in the header
/// "RequestVerificationToken". An endpoint that no browser calls, such as the bank's webhook, opts out with DisableAntiforgery().
/// </summary>
internal static class ApiAntiforgery
{
    public static IServiceCollection AddApiAntiforgery(this IServiceCollection services) => services.AddAntiforgery(options =>
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        // The API only reads the header. Looking in a form as well would fail on a broken one.
        options.SuppressReadingTokenFromFormBody = true;
    });

    /// <summary>
    /// Must come after the authentication, because a token belongs to who is logged in. ASP.NET Core's own UseAntiforgery
    /// isn't enough: it only protects endpoints that read a form, and these read JSON.
    /// </summary>
    public static void UseApiAntiforgery(this WebApplication app) => app.Use(async (context, next) =>
    {
        var optedOut = context.GetEndpoint()?.Metadata.GetMetadata<IAntiforgeryMetadata>() is { RequiresValidation: false };
        // A request that only reads, such as GET, is always valid.
        if (optedOut || await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
        {
            await next(context);
            return;
        }

        await TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "The antiforgery token is missing or wrong. Get a new one and try again.",
            extensions: [new("code", "invalid_antiforgery_token")]).ExecuteAsync(context);
    });

    /// <summary>GET /api/antiforgery hands out the token. Sign-up and login need it too, so it works without a login.</summary>
    public static void MapApiAntiforgery(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/antiforgery", (IAntiforgery antiforgery, HttpContext context) =>
            TypedResults.Ok(new AntiforgeryResponse(antiforgery.GetAndStoreTokens(context).RequestToken))).AllowAnonymous();
}
