using EWallet.Shared;
using EWallet.Transactions.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EWallet.Transactions;

public static class TransactionsModule
{
    public static IServiceCollection AddTransactionsModule(this IServiceCollection services, string connectionString)
    {
        services.TryAddSingleton(TimeProvider.System);

        return services
            .AddModuleDatabase<TransactionsDbContext>(connectionString, TransactionsDbContext.Schema)
            .AddScoped<NewTransactions>()
            .AddScoped<Transfers>()
            .AddScoped<TopUps>()
            .AddScoped<ITransactions, BankResults>()
            .AddScoped<TransactionHistory>();
    }

    public static void MapTransactionsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        TransferEndpoint.Map(endpoints);
        TopUpEndpoint.Map(endpoints);
        HistoryEndpoints.Map(endpoints);
    }
}
