using System.Security.Claims;
using EWallet.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Transactions;

internal sealed record TransferResponse(Guid TransactionId, string Status);

/// <summary>POST /api/transfers. A customer sends money from their own wallet to another phone number (PRD-004).</summary>
internal static class TransferEndpoint
{
    private const string KeyHeader = "Idempotency-Key";

    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/transfers", SendAsync).RequireAuthorization(policy => policy.RequireRole(RoleNames.Customer));

    private static async Task<IResult> SendAsync(
        TransferRequest request,
        [FromHeader(Name = KeyHeader)] string? idempotencyKey,
        ClaimsPrincipal user,
        Transfers transfers,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(idempotencyKey, out var key))
        {
            return InvalidInput(new() { [KeyHeader] = ["Send a new GUID with every new operation."] });
        }

        var (outcome, transaction) = await transfers.SendAsync(user.Identity!.Name!, key, request, cancellationToken);
        return (outcome, transaction) switch
        {
            (TransferOutcome.Completed, { } sent) => TypedResults.Ok(new TransferResponse(sent.Id, sent.Status.ToString())),
            // "status" is already the HTTP status in an error answer.
            (TransferOutcome.KeyUsed, { } first) => Refused(
                StatusCodes.Status409Conflict, "idempotency_key_used", "This request was already sent.",
                new("transactionId", first.Id), new("transactionStatus", first.Status.ToString())),
            (TransferOutcome.InvalidInput, _) => InvalidInput(request.FindErrors()),
            (TransferOutcome.WalletNotFound, _) => Refused(
                StatusCodes.Status404NotFound, "wallet_not_found", "There is no wallet with this phone number."),
            (TransferOutcome.ToSelf, _) => Refused(
                StatusCodes.Status422UnprocessableEntity, "transfer_to_self", "You can't send money to yourself."),
            (TransferOutcome.InsufficientFunds, _) => Refused(
                StatusCodes.Status422UnprocessableEntity, "insufficient_funds", "The available balance is too low."),
            _ => throw new InvalidOperationException($"The transfer ended with {outcome}, which has no answer."),
        };
    }

    private static IResult InvalidInput(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);

    private static IResult Refused(int status, string code, string title, params KeyValuePair<string, object?>[] more) =>
        TypedResults.Problem(statusCode: status, title: title, extensions: [new("code", code), .. more]);
}
