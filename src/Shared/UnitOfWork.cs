using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EWallet.Shared;

/// <summary>
/// Lets several modules save together: everything they save during the work is kept, or nothing is (TDR-012).
/// Use it once per business operation, and let every error leave the work, so that nothing is saved.
/// </summary>
public sealed class UnitOfWork(IServiceProvider scope, IEnumerable<ModuleDatabase> databases, ILogger<UnitOfWork> logger)
{
    /// <summary>
    /// Runs the work in one database transaction, shared by the DbContexts of this scope. After a short database
    /// problem the whole work runs again (TDR-009 §8), so it must load and add what it needs itself, and do nothing
    /// outside the database. Entities that this scope loaded earlier are forgotten, so the work reads current rows.
    /// An object that was loaded before must be loaded again inside the work: changes to the old one aren't saved.
    /// An error while cleaning up the transaction is only logged. If everything was saved, the operation counts as done.
    /// </summary>
    /// <exception cref="CommitResultUnknownException">The connection broke during the commit. The work isn't run again.</exception>
    public async Task ExecuteAsync(Func<Task> work, CancellationToken cancellationToken = default)
    {
        DbContext[] contexts = [.. databases.Select(database => (DbContext)scope.GetRequiredService(database.ContextType))];

        if (contexts.Any(context => context.ChangeTracker.HasChanges()))
        {
            throw new InvalidOperationException("A unit of work can't start with unsaved changes. Make them inside the work.");
        }

        ForgetEntities(contexts);

        await contexts[0].Database.CreateExecutionStrategy()
            .ExecuteAsync(token => RunOnceAsync(contexts, work, token), cancellationToken);
    }

    private async Task RunOnceAsync(DbContext[] contexts, Func<Task> work, CancellationToken cancellationToken)
    {
        var transaction = await contexts[0].Database.BeginTransactionAsync(cancellationToken);
        var opened = new Stack<IDbContextTransaction>([transaction]);
        try
        {
            foreach (var context in contexts.Skip(1))
            {
                if (await context.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken) is { } joined)
                {
                    opened.Push(joined);
                }
            }

            await work();
            await CommitAsync(transaction);
        }
        catch
        {
            // The contexts must not remember what the work did: it may run again, or nobody knows what was saved.
            ForgetEntities(contexts);
            throw;
        }
        finally
        {
            await CleanUpAsync(contexts, opened);
        }
    }

    /// <summary>
    /// Ends the transaction for every context. It never throws, because its error would replace the one that made the work
    /// fail, and then the work wouldn't run again, or the caller wouldn't hear that the commit result is unknown.
    /// </summary>
    private async Task CleanUpAsync(DbContext[] contexts, Stack<IDbContextTransaction> opened)
    {
        var isClean = true;
        // First the contexts that joined the transaction, and last the one that owns it.
        foreach (var transaction in opened)
        {
            isClean &= await TryAsync(() => transaction.DisposeAsync().AsTask());
        }

        if (isClean)
        {
            return;
        }

        // EF Core doesn't finish a cleanup that failed. A context would still think that it is in the transaction, and refuse
        // the next attempt, or a query outside a unit of work. So each one forgets it. Closing the connection then makes the
        // database undo what wasn't committed.
        foreach (var context in contexts)
        {
            await TryAsync(() => context.Database.UseTransactionAsync(null));
            await TryAsync(context.Database.CloseConnectionAsync);
        }
    }

    private async Task<bool> TryAsync(Func<Task> cleanUp)
    {
        try
        {
            await cleanUp();
            return true;
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "A database transaction couldn't be cleaned up. This doesn't change the result of the operation.");
            return false;
        }
    }

    private static void ForgetEntities(DbContext[] contexts)
    {
        foreach (var context in contexts)
        {
            context.ChangeTracker.Clear();
        }
    }

    private static async Task CommitAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (Exception error)
        {
            // The database may have saved everything before the connection broke. Running the work again could then
            // move the money twice, so this error is wrapped in one that the execution strategy doesn't retry.
            throw new CommitResultUnknownException(error);
        }
    }
}
