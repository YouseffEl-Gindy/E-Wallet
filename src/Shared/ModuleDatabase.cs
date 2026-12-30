using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Shared;

/// <summary>Tells the Host which DbContext a module owns, so it can apply that module's migrations.</summary>
public sealed record ModuleDatabase(Type ContextType);

public static class ModuleDatabaseExtensions
{
    /// <summary>Registers a module's DbContext, with its migrations history in the module's own schema (TDR-012).</summary>
    public static IServiceCollection AddModuleDatabase<TContext>(
        this IServiceCollection services, string connectionString, string schema)
        where TContext : DbContext
    {
        services.AddDbContext<TContext>(options => options.UseSqlServer(connectionString, sqlServer => sqlServer
            .MigrationsHistoryTable("__EFMigrationsHistory", schema)
            .EnableRetryOnFailure()));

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
}
