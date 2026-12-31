using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Shared;

/// <summary>
/// Lets several modules save together: everything they save during the work is kept, or nothing is (TDR-012).
/// Use it once per business operation, and let every error leave the work, so that nothing is saved.
/// </summary>
public sealed class UnitOfWork(IServiceProvider scope, IEnumerable<ModuleDatabase> databases)
{
    /// <summary>
    /// Runs the work in one database transaction, shared by the DbContexts of this scope. After a short database
    /// problem the whole work runs again (TDR-009 §8), so it must load and add what it needs itself, and do nothing
    /// outside the database. Entities that this scope loaded earlier are forgotten, so the work reads current rows.
    /// An object that was loaded before must be loaded again inside the work: changes to the old one aren't saved.
    /// </summary>
    /// <exception cref="CommitResultUnknownException">The connection broke during the commit.</exception>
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

    private static async Task RunOnceAsync(DbContext[] contexts, Func<Task> work, CancellationToken cancellationToken)
    {
        await using var transaction = await contexts[0].Database.BeginTransactionAsync(cancellationToken);
        var joined = new List<IDbContextTransaction?>();
        try
        {
            foreach (var context in contexts.Skip(1))
            {
                joined.Add(await context.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken));
            }

            await work();
            await CommitAsync(transaction);
        }
        catch
        {
            // Nothing was saved, so the contexts must not remember it either: the work may run again.
            ForgetEntities(contexts);
            throw;
        }
        finally
        {
            // This only takes the other contexts out of the transaction. The first one owns it.
            foreach (var context in joined.OfType<IDbContextTransaction>())
            {
                await context.DisposeAsync();
            }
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
