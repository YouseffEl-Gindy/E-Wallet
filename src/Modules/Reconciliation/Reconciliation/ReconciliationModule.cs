using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Reconciliation;

public static class ReconciliationModule
{
    public static IServiceCollection AddReconciliationModule(this IServiceCollection services, string connectionString) =>
        services.AddModuleDatabase<ReconciliationDbContext>(connectionString, ReconciliationDbContext.Schema);
}
