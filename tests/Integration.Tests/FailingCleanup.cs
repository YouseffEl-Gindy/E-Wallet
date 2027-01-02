using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage;

namespace EWallet.Integration.Tests;

/// <summary>
/// Makes the cleanup of the next transaction fail, like after a lost connection. There it depends on the moment whether it
/// fails, and here it always does. Nothing is cleaned up then: the transaction stays open, for EF Core and for the database.
/// </summary>
public sealed class FailingCleanup : IInterceptor
{
    public const string Message = "The cleanup of the transaction failed.";

    public bool OfTheTransaction { get; set; }

    public bool OfAJoinedContext { get; set; }

    public static void AddTo(DbContextOptionsBuilder options, FailingCleanup cleanup) =>
        options.AddInterceptors(cleanup).ReplaceService<IRelationalTransactionFactory, Factory>();

    private bool FailsNow(bool isJoined)
    {
        var fails = isJoined ? OfAJoinedContext : OfTheTransaction;
        if (fails && isJoined)
        {
            OfAJoinedContext = false;
        }
        else if (fails)
        {
            OfTheTransaction = false;
        }

        return fails;
    }

    private sealed class Factory(ISqlGenerationHelper sql) : IRelationalTransactionFactory
    {
        public RelationalTransaction Create(
            IRelationalConnection connection, DbTransaction transaction, Guid transactionId,
            IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger, bool transactionOwned) =>
            new Transaction(connection, transaction, transactionId, logger, transactionOwned, sql);
    }

    // EF Core's own transaction for SQL Server, which the app uses too. Nothing else changes, so the tests that don't ask for
    // a failure still test the real one. EF Core may change this class without notice, so an update can need a change here.
#pragma warning disable EF1001
    private sealed class Transaction(
        IRelationalConnection connection, DbTransaction transaction, Guid transactionId,
        IDiagnosticsLogger<DbLoggerCategory.Database.Transaction> logger, bool transactionOwned, ISqlGenerationHelper sql)
        : SqlServerTransaction(connection, transaction, transactionId, logger, transactionOwned, sql)
#pragma warning restore EF1001
    {
        private readonly FailingCleanup _cleanup = connection.Context.GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()!.Interceptors!.OfType<FailingCleanup>().Single();

        private readonly bool _isJoined = !transactionOwned;
        private bool _failed;

        // The real one remembers that it was disposed before it fails, so a second try does nothing.
        public override ValueTask DisposeAsync()
        {
            if (_failed)
            {
                return ValueTask.CompletedTask;
            }

            _failed = _cleanup.FailsNow(_isJoined);
            return _failed ? throw new InvalidOperationException(Message) : base.DisposeAsync();
        }

        public override void Dispose()
        {
            if (!_failed)
            {
                base.Dispose();
            }
        }
    }
}

/// <summary>Adds the <see cref="FailingCleanup"/> to every DbContext of the app.</summary>
internal sealed class FailingCleanupConfiguration<TContext>(FailingCleanup cleanup) : IDbContextOptionsConfiguration<TContext>
    where TContext : DbContext
{
    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder) =>
        FailingCleanup.AddTo(optionsBuilder, cleanup);
}
