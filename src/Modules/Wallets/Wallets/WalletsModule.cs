using EWallet.Shared;
using EWallet.Wallets.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Wallets;

public static class WalletsModule
{
    public static IServiceCollection AddWalletsModule(this IServiceCollection services, string connectionString) =>
        services
            .AddModuleDatabase<WalletsDbContext>(connectionString, WalletsDbContext.Schema)
            .AddScoped<IWallets, WalletService>();

    public static void MapWalletsEndpoints(this IEndpointRouteBuilder endpoints) => WalletEndpoint.Map(endpoints);
}
