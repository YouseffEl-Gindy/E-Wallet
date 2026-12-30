using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.BankIntegration;

public static class BankIntegrationModule
{
    public static IServiceCollection AddBankIntegrationModule(this IServiceCollection services, string connectionString) =>
        services.AddModuleDatabase<BankIntegrationDbContext>(connectionString, BankIntegrationDbContext.Schema);
}
