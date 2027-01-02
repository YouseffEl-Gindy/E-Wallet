using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.BankSimulator;

/// <summary>What the wallet sends for a top-up or a withdrawal (TDR-010).</summary>
internal sealed record NewBankRequest(Guid? Reference, string? Type, long? AmountMinor)
{
    /// <summary>What is wrong with each field, by its JSON name. Empty if everything is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (Reference is null || Reference == Guid.Empty)
        {
            errors["reference"] = ["Send the ID of the transaction."];
        }

        if (Choice.Read<BankRequestType>(Type) is null)
        {
            errors["type"] = Choice.WrongName<BankRequestType>();
        }

        if (AmountMinor is null or <= 0)
        {
            errors["amountMinor"] = ["Send an amount above 0, in minor units."];
        }

        return errors;
    }
}

/// <summary>The bank's own addresses. Only the secret key opens them, and no login does (TDR-017).</summary>
internal static class BankEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var requests = endpoints.MapGroup("/bank-simulator/requests")
            .RequireAuthorization(policy => policy.AddAuthenticationSchemes(BankKeyHandler.SchemeName).RequireAuthenticatedUser())
            // The wallet calls them, not a browser.
            .DisableAntiforgery();
        requests.MapPost("", ReceiveAsync);
        requests.MapGet("/{reference}", LookUpAsync);
    }

    private static async Task<IResult> ReceiveAsync(NewBankRequest request, SimulatedBank bank, CancellationToken cancellationToken)
    {
        if (request.FindErrors() is { Count: > 0 } errors)
        {
            return TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);
        }

        var answer = await bank.ReceiveAsync(
            request.Reference!.Value, Choice.Read<BankRequestType>(request.Type)!.Value, request.AmountMinor!.Value, cancellationToken);
        return answer is null ? Unavailable() : TypedResults.Ok(answer);
    }

    private static async Task<IResult> LookUpAsync(Guid reference, SimulatedBank bank, CancellationToken cancellationToken)
    {
        if (!await bank.IsAvailableAsync(cancellationToken))
        {
            return Unavailable();
        }

        return await bank.LookUpAsync(reference, cancellationToken) is { } answer ? TypedResults.Ok(answer) : TypedResults.NotFound();
    }

    private static IResult Unavailable() => TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
}
