using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EWallet.Integration.Tests;

/// <summary>Really ends the connection to the database around the next commit. The app can't see whether it was saved.</summary>
public sealed class LostCommit : DbTransactionInterceptor
{
    public bool BeforeSaving { get; set; }

    public bool AfterSaving { get; set; }

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        if (BeforeSaving)
        {
            BeforeSaving = false;
            // The commit itself fails then.
            await TestDatabase.LoseConnectionAsync((SqlConnection)transaction.Connection!);
        }

        return result;
    }

    public override async Task TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (AfterSaving)
        {
            AfterSaving = false;
            await TestDatabase.LoseConnectionAsync((SqlConnection)eventData.Context!.Database.GetDbConnection());
            throw new TimeoutException("The answer to the commit was lost.");
        }
    }
}

/// <summary>Adds the <see cref="LostCommit"/> to every DbContext of the app.</summary>
internal sealed class LostCommitConfiguration<TContext>(LostCommit lostCommit) : IDbContextOptionsConfiguration<TContext>
    where TContext : DbContext
{
    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(lostCommit);
}
