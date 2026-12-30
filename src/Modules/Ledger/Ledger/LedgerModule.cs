using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Ledger;

public static class LedgerModule
{
    public static IServiceCollection AddLedgerModule(this IServiceCollection services, string connectionString) =>
        services.AddModuleDatabase<LedgerDbContext>(connectionString, LedgerDbContext.Schema);
}
