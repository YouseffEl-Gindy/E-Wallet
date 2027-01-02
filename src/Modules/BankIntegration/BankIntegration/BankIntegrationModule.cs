using EWallet.BankIntegration.Contracts;
using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EWallet.BankIntegration;

public static class BankIntegrationModule
{
    public static IServiceCollection AddBankIntegrationModule(this IServiceCollection services, string connectionString)
    {
        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddModuleDatabase<BankIntegrationDbContext>(connectionString, BankIntegrationDbContext.Schema)
            .AddScoped<IBankOutbox, BankOutbox>();
    }
}
