using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EWallet.Shared;

/// <summary>Tells the Host which DbContext a module owns, so it can apply that module's migrations.</summary>
public sealed record ModuleDatabase(Type ContextType);

public static class ModuleDatabaseExtensions
{
    // SqlClient reports a connection that was lost in the middle of a transaction with this number. EF Core doesn't
    // count it as a short problem by itself, so without it the unit of work wouldn't run again (TDR-009 §8).
    // A few other severe errors have the same number. They are retried too. In a unit of work that is safe: nothing is committed yet.
    private const int LostConnection = 0;

    /// <summary>
    /// Registers a module's DbContext, with its migrations history in the module's own schema (TDR-012).
    /// All the DbContexts of one scope use the same connection, so a <see cref="UnitOfWork"/> can join them.
    /// Use them one after another: work that runs in parallel needs a scope of its own.
    /// </summary>
    public static IServiceCollection AddModuleDatabase<TContext>(
        this IServiceCollection services, string connectionString, string schema)
        where TContext : DbContext
    {
        var shared = services.Where(service => service.ServiceType == typeof(SharedDatabase))
            .Select(service => (SharedDatabase)service.ImplementationInstance!).SingleOrDefault();
        if (shared is not null && shared.ConnectionString != connectionString)
        {
            throw new InvalidOperationException("All modules must use the same connection string, because they save together (TDR-012).");
        }

        services.TryAddSingleton(new SharedDatabase(connectionString));
        services.TryAddScoped(_ => new SqlConnection(connectionString));
        services.TryAddScoped<UnitOfWork>();
        services.AddDbContext<TContext>((scope, options) => options.UseSqlServer(
            scope.GetRequiredService<SqlConnection>(),
            sqlServer => sqlServer.MigrationsHistoryTable("__EFMigrationsHistory", schema).EnableRetryOnFailure([LostConnection])));

        return services.AddSingleton(new ModuleDatabase(typeof(TContext)));
    }

    /// <summary>Applies every module's migrations. Throws if one fails, so the app never starts half-ready.</summary>
    public static async Task MigrateModuleDatabasesAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        foreach (var database in scope.ServiceProvider.GetServices<ModuleDatabase>())
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(database.ContextType);
            await context.Database.MigrateAsync();
        }
    }

    /// <summary>The one connection string of the app. A class and not a record, so it is never printed by accident.</summary>
    private sealed class SharedDatabase(string connectionString)
    {
        public string ConnectionString { get; } = connectionString;
    }
}
