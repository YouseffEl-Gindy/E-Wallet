using EWallet.Ledger.Contracts;
using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EWallet.Ledger;

public static class LedgerModule
{
    public static IServiceCollection AddLedgerModule(this IServiceCollection services, string connectionString)
    {
        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddModuleDatabase<LedgerDbContext>(connectionString, LedgerDbContext.Schema)
            .AddScoped<ILedger, LedgerService>();
    }
}
