using Microsoft.AspNetCore.WebUtilities;

namespace EWallet.Host;

/// <summary>Every error is a ProblemDetails answer with a fixed code that the web app reads (TDR-018).</summary>
internal static class ApiErrors
{
    public static IServiceCollection AddApiErrors(this IServiceCollection services) => services
        // By default, a request that can't be read answers 500 in development and 400 elsewhere. It is always 400 here.
        .Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false)
        .AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            // An error that no module gave its own code: 404 becomes "not_found", for example.
            context.ProblemDetails.Extensions.TryAdd("code", CodeOf(context.HttpContext.Response.StatusCode)));

    public static void UseApiErrors(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
    }

    private static string CodeOf(int status) => ReasonPhrases.GetReasonPhrase(status).ToLowerInvariant().Replace(' ', '_');
}
