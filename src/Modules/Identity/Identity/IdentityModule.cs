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
            .AddIdentityCore<User>(options =>
            {
                options.Password = new PasswordOptions
                {
                    // A minimum length, and not only spaces, which is always refused. There is no other rule (PRD-007 AU-10).
                    RequiredLength = PasswordRule.MinLength,
                    RequireDigit = false,
                    RequireLowercase = false,
                    RequireNonAlphanumeric = false,
                    RequireUppercase = false,
                };
                options.Lockout = new LockoutOptions { MaxFailedAccessAttempts = 5, DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15) };
            })
            .AddRoles<IdentityRole<long>>()
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddSignInManager();

        // All the cookies of ASP.NET Core Identity, although only the first one is used: when a session has ended, it also
        // deletes the others, and fails if they aren't registered.
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        // JavaScript can't read this cookie: that is the default.
        services.ConfigureApplicationCookie(options =>
        {
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
        });
        // Every request checks in the database that the session hasn't ended, so a logout works at once and everywhere. The
        // check also starts the 8 hours again. With the default of 30 minutes, a use shortly after the login wouldn't.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.AddAuthorization();

        return services.AddScoped<SignUp>().AddScoped<Sessions>().AddScoped<Branches>().AddScoped<FirstAdmin>();
    }

    /// <summary>Creates the admin from the settings if there is none yet. Throws if it can't, so the app never starts without one.</summary>
    public static async Task CreateFirstAdminAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FirstAdmin>().CreateIfMissingAsync();
    }

    public static void MapIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        SignUpEndpoint.Map(endpoints);
        SessionEndpoints.Map(endpoints);
        BranchEndpoints.Map(endpoints);
        CustomerLookupEndpoint.Map(endpoints);
    }
}
