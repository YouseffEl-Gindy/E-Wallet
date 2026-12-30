using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Transactions;

public static class TransactionsModule
{
    public static IServiceCollection AddTransactionsModule(this IServiceCollection services, string connectionString) =>
        services.AddModuleDatabase<TransactionsDbContext>(connectionString, TransactionsDbContext.Schema);
}
