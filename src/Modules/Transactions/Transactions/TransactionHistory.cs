using EWallet.Wallets.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Transactions;

/// <summary>
/// What a customer may see of their own transactions, including the transfers they received (PRD-007 WA-09), and a branch of
/// the operations it made (PRD-007 §3).
/// </summary>
internal sealed class TransactionHistory(TransactionsDbContext database, IWallets wallets)
{
    private const int PageSize = 20;

    /// <summary>One transaction, or null if it doesn't exist or belongs to someone else.</summary>
    /// <param name="phoneNumber">Of the logged-in customer, in its standard form.</param>
    /// <param name="id">The transaction.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TransactionResponse?> FindAsync(string phoneNumber, Guid id, CancellationToken cancellationToken)
    {
        var walletId = await FindWalletAsync(phoneNumber, cancellationToken);
        return await FindOwnAsync(walletId, id, cancellationToken) is { } transaction
            ? (await DescribeAsync(walletId, [transaction], cancellationToken))[0]
            : null;
    }

    /// <summary>One operation that this branch made, or null if it doesn't exist or someone else made it.</summary>
    public async Task<TransactionResponse?> FindForBranchAsync(long branchId, Guid id, CancellationToken cancellationToken) =>
        await database.Transactions.AsNoTracking()
            .SingleOrDefaultAsync(transaction => transaction.Id == id && transaction.BranchId == branchId, cancellationToken) is { } transaction
            ? (await DescribeAsync(transaction.WalletId, [transaction], cancellationToken))[0]
            : null;

    /// <summary>The newest transactions, or the ones that follow <paramref name="after"/>. Null if that one isn't the customer's.</summary>
    /// <param name="phoneNumber">Of the logged-in customer, in its standard form.</param>
    /// <param name="after">The last transaction of the page before. Null for the first page.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<TransactionListResponse?> ListAsync(string phoneNumber, Guid? after, CancellationToken cancellationToken)
    {
        var walletId = await FindWalletAsync(phoneNumber, cancellationToken);
        var transactions = OwnedBy(walletId);
        if (after is { } lastId)
        {
            if (await FindOwnAsync(walletId, lastId, cancellationToken) is not { } last)
            {
                return null;
            }

            // The ID decides between equal times, so no transaction is repeated or missing. SQL Server compares the IDs here
            // and in the sorting below, in its own order, which isn't the order of .NET.
            transactions = transactions.Where(transaction => transaction.CreatedAt < last.CreatedAt
                || (transaction.CreatedAt == last.CreatedAt && transaction.Id.CompareTo(last.Id) < 0));
        }

        // One more than the page, to know whether there is a next one.
        var found = await transactions
            .OrderByDescending(transaction => transaction.CreatedAt).ThenByDescending(transaction => transaction.Id)
            .Take(PageSize + 1).ToListAsync(cancellationToken);
        var page = found.Take(PageSize).ToList();
        return new(await DescribeAsync(walletId, page, cancellationToken), found.Count > PageSize ? page[^1].Id : null);
    }

    private async Task<long> FindWalletAsync(string phoneNumber, CancellationToken cancellationToken) =>
        (await wallets.FindAsync(phoneNumber, cancellationToken)
            ?? throw new InvalidOperationException("The logged-in customer has no wallet.")).Id;

    private IQueryable<Transaction> OwnedBy(long walletId) => database.Transactions.AsNoTracking()
        .Where(transaction => transaction.WalletId == walletId || transaction.RecipientWalletId == walletId);

    private Task<Transaction?> FindOwnAsync(long walletId, Guid id, CancellationToken cancellationToken) =>
        OwnedBy(walletId).SingleOrDefaultAsync(transaction => transaction.Id == id, cancellationToken);

    /// <summary>Each transaction as this wallet sees it: of a transfer, the other side.</summary>
    private async Task<List<TransactionResponse>> DescribeAsync(
        long walletId, IReadOnlyCollection<Transaction> transactions, CancellationToken cancellationToken)
    {
        var others = transactions.Select(OtherWallet).OfType<long>().Distinct().ToList();
        var phoneNumbers = await wallets.FindPhoneNumbersAsync(others, cancellationToken);
        return [.. transactions.Select(transaction => new TransactionResponse(
            transaction.Id,
            transaction.Type.ToString(),
            transaction.AmountMinor,
            transaction.Status.ToString(),
            transaction.FailureReason?.ToString(),
            transaction.RecipientWalletId is null ? null : transaction.WalletId == walletId ? "Sent" : "Received",
            OtherWallet(transaction) is { } other ? phoneNumbers[other] : null,
            transaction.CreatedAt,
            transaction.FinishedAt))];

        long? OtherWallet(Transaction transaction) =>
            transaction.RecipientWalletId == walletId ? transaction.WalletId : transaction.RecipientWalletId;
    }
}
