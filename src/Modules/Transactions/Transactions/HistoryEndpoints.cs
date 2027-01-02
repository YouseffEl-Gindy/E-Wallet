using System.Security.Claims;
using EWallet.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EWallet.Transactions;

/// <param name="TransactionId">The same ID that the operation answered when it was made.</param>
/// <param name="Type">TopUp, Withdrawal or Transfer.</param>
/// <param name="AmountMinor">In minor units.</param>
/// <param name="Status">Pending, Completed or Failed.</param>
/// <param name="FailureReason">DeclinedByBank, BankUnreachable or TechnicalError. Null unless it Failed.</param>
/// <param name="Direction">Sent or Received. Null unless it is a transfer.</param>
/// <param name="OtherPhoneNumber">Who got the money, or who sent it. Null unless it is a transfer.</param>
/// <param name="CreatedAt">When it was accepted.</param>
/// <param name="FinishedAt">When it became Completed or Failed. Null while it is Pending.</param>
internal sealed record TransactionResponse(
    Guid TransactionId,
    string Type,
    long AmountMinor,
    string Status,
    string? FailureReason,
    string? Direction,
    string? OtherPhoneNumber,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt);

/// <param name="Transactions">Newest first.</param>
/// <param name="Next">Send it as "after" to get the next page. Null on the last page.</param>
internal sealed record TransactionListResponse(IReadOnlyList<TransactionResponse> Transactions, Guid? Next);

/// <summary>
/// GET /api/transactions and GET /api/transactions/{id}. A customer follows their own operations (PRD-001 §3). A branch can
/// only ask for one that it made.
/// </summary>
internal static class HistoryEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var transactions = endpoints.MapGroup("/api/transactions");
        transactions.MapGet("", async (Guid? after, ClaimsPrincipal user, TransactionHistory history, CancellationToken cancellationToken) =>
            OkOrNotFound(await history.ListAsync(user.Identity!.Name!, after, cancellationToken)))
            .RequireAuthorization(policy => policy.RequireRole(RoleNames.Customer));
        transactions.MapGet("/{id}", async (Guid id, ClaimsPrincipal user, TransactionHistory history, CancellationToken cancellationToken) =>
            OkOrNotFound(user.IsInRole(RoleNames.Branch)
                ? await history.FindForBranchAsync(user.GetBranchId(), id, cancellationToken)
                : await history.FindAsync(user.Identity!.Name!, id, cancellationToken)))
            .RequireAuthorization(policy => policy.RequireRole(RoleNames.Customer, RoleNames.Branch));
    }

    // Someone else's transaction gets the same answer as one that doesn't exist (TDR-018).
    private static IResult OkOrNotFound<T>(T? found) => found is null ? TypedResults.NotFound() : TypedResults.Ok(found);
}
