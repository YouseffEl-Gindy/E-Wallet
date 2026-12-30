using EWallet.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, string connectionString) =>
        services.AddModuleDatabase<IdentityDbContext>(connectionString, IdentityDbContext.Schema);
}
