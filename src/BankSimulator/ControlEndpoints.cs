using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.BankSimulator;

/// <param name="Scenario">The name of a <see cref="BankSimulator.Scenario"/>.</param>
/// <param name="WebhookDelaySeconds">0 to 300. Without it, the chosen one stays.</param>
internal sealed record ChooseSettingsRequest(string? Scenario, int? WebhookDelaySeconds)
{
    /// <summary>What is wrong with each field, by its JSON name. Empty if everything is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (Choice.Read<Scenario>(Scenario) is null)
        {
            errors["scenario"] = Choice.WrongName<Scenario>();
        }

        if (WebhookDelaySeconds is < SimulatorSettings.MinDelaySeconds or > SimulatorSettings.MaxDelaySeconds)
        {
            errors["webhookDelaySeconds"] =
                [$"Enter a delay from {SimulatorSettings.MinDelaySeconds} to {SimulatorSettings.MaxDelaySeconds} seconds."];
        }

        return errors;
    }
}

/// <param name="Status">Approved, Pending or Failed.</param>
internal sealed record ChangeStatusRequest(string? Status);

/// <summary>The control API, where an admin chooses how the bank answers (PRD-005 §4).</summary>
internal static class ControlEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints, string adminRole)
    {
        var control = endpoints.MapGroup("/api/bank-simulator").RequireAuthorization(policy => policy.RequireRole(adminRole));
        control.MapGet("/settings", async (BankControl bank, CancellationToken cancellationToken) =>
            TypedResults.Ok(await bank.ReadSettingsAsync(cancellationToken)));
        control.MapPut("/settings", ChooseAsync);
        control.MapGet("/requests", async (BankControl bank, CancellationToken cancellationToken) =>
            TypedResults.Ok(await bank.ListLatestAsync(cancellationToken)));
        control.MapPut("/requests/{reference}/status", ChangeStatusAsync);
    }

    private static async Task<IResult> ChooseAsync(ChooseSettingsRequest request, BankControl bank, CancellationToken cancellationToken) =>
        request.FindErrors() is { Count: > 0 } errors
            ? InvalidInput(errors)
            : TypedResults.Ok(await bank.ChooseAsync(
                Choice.Read<Scenario>(request.Scenario)!.Value, request.WebhookDelaySeconds, cancellationToken));

    private static async Task<IResult> ChangeStatusAsync(
        Guid reference, ChangeStatusRequest request, BankControl bank, CancellationToken cancellationToken)
    {
        if (Choice.Read<BankStatus>(request.Status) is not { } status)
        {
            return InvalidInput(new() { ["status"] = Choice.WrongName<BankStatus>() });
        }

        return await bank.ChangeStatusAsync(reference, status, cancellationToken) switch
        {
            StatusChange.Changed => TypedResults.NoContent(),
            StatusChange.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "This request is still Pending. Only a final status can be changed.",
                extensions: [new("code", "bank_request_pending")]),
        };
    }

    private static IResult InvalidInput(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);
}
