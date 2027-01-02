using Microsoft.AspNetCore.Http;

namespace EWallet.Transactions;

internal sealed record OperationResponse(Guid TransactionId, string Status);

/// <summary>Turns the result of a new operation into its HTTP answer (TDR-018).</summary>
internal static class OperationAnswers
{
    public const string KeyHeader = "Idempotency-Key";

    public static IResult WrongKey() => InvalidInput(new() { [KeyHeader] = ["Send a new GUID with every new operation."] });

    /// <param name="result">What happened.</param>
    /// <param name="acceptedStatus">200 for an operation that is done at once, and 202 for one that waits for the bank.</param>
    /// <param name="errors">What is wrong with each field of the request.</param>
    public static IResult Describe(OperationResult result, int acceptedStatus, Dictionary<string, string[]> errors) =>
        (result.Outcome, result.Transaction) switch
        {
            (OperationOutcome.Accepted, { } saved) => TypedResults.Json(
                new OperationResponse(saved.Id, saved.Status.ToString()), statusCode: acceptedStatus),
            // "status" is already the HTTP status in an error answer.
            (OperationOutcome.KeyUsed, { } first) => Refused(
                StatusCodes.Status409Conflict, "idempotency_key_used", "This request was already sent.",
                new("transactionId", first.Id), new("transactionStatus", first.Status.ToString())),
            (OperationOutcome.InvalidInput, _) => InvalidInput(errors),
            (OperationOutcome.WalletNotFound, _) => Refused(
                StatusCodes.Status404NotFound, "wallet_not_found", "There is no wallet with this phone number."),
            (OperationOutcome.ToSelf, _) => Refused(
                StatusCodes.Status422UnprocessableEntity, "transfer_to_self", "You can't send money to yourself."),
            (OperationOutcome.InsufficientFunds, _) => Refused(
                StatusCodes.Status422UnprocessableEntity, "insufficient_funds", "The available balance is too low."),
            _ => throw new InvalidOperationException($"The operation ended with {result.Outcome}, which has no answer."),
        };

    private static IResult InvalidInput(Dictionary<string, string[]> errors) =>
        TypedResults.ValidationProblem(errors, extensions: [new("code", "invalid_input")]);

    private static IResult Refused(int status, string code, string title, params KeyValuePair<string, object?>[] more) =>
        TypedResults.Problem(statusCode: status, title: title, extensions: [new("code", code), .. more]);
}
