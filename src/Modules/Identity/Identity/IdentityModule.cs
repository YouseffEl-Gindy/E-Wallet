using EWallet.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Identity;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, string connectionString)
    {
        services.AddModuleDatabase<IdentityDbContext>(connectionString, IdentityDbContext.Schema);

        // When the database refuses a repeated national ID, its error names the number, and EF Core would write that
        // error to the log (TDR-013). The error itself still reaches the caller.
        services.ConfigureDbContext<IdentityDbContext>(options =>
            options.ConfigureWarnings(warnings => warnings.Ignore(CoreEventId.SaveChangesFailed)));

        services
            .AddIdentityCore<User>(options => options.Password = new PasswordOptions
            {
                // A minimum length, and not only spaces, which is always refused. There is no other rule (PRD-007 AU-10).
                RequiredLength = SignUpRequest.MinPasswordLength,
                RequireDigit = false,
                RequireLowercase = false,
                RequireNonAlphanumeric = false,
                RequireUppercase = false,
            })
            .AddRoles<IdentityRole<long>>()
            .AddEntityFrameworkStores<IdentityDbContext>();

        return services.AddScoped<SignUp>();
    }

    public static void MapIdentityEndpoints(this IEndpointRouteBuilder endpoints) => SignUpEndpoint.Map(endpoints);
}
