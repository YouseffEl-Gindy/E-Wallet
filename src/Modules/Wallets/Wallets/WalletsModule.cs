using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Wallets;

public static class WalletsModule
{
    public static IServiceCollection AddWalletsModule(this IServiceCollection services, string connectionString) =>
        services.AddModuleDatabase<WalletsDbContext>(connectionString, WalletsDbContext.Schema);
}
