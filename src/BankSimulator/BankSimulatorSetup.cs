using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EWallet.BankSimulator;

/// <summary>Connects the simulated bank to the app that runs it (TDR-017). The wallet itself only calls it by HTTP.</summary>
public static class BankSimulatorSetup
{
    /// <param name="services">The app's services.</param>
    /// <param name="connectionString">The wallet's database. The bank only uses its own schema there.</param>
    /// <param name="apiKey">The secret key that opens the bank's addresses.</param>
    /// <param name="webhookAddress">The wallet's address for the bank's webhooks.</param>
    /// <param name="webhookSecret">Signs the webhooks. The wallet has the same one.</param>
    public static IServiceCollection AddBankSimulator(
        this IServiceCollection services, string connectionString, string apiKey, Uri webhookAddress, string webhookSecret)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<BankSimulatorDbContext>(options => options.UseSqlServer(
            connectionString,
            sqlServer => sqlServer.MigrationsHistoryTable("__EFMigrationsHistory", BankSimulatorDbContext.Schema).EnableRetryOnFailure()));
        services.AddAuthentication().AddScheme<BankKeyOptions, BankKeyHandler>(BankKeyHandler.SchemeName, options => options.Key = apiKey);
        services.AddHttpClient(WebhookSender.ClientName, client => client.Timeout = TimeSpan.FromSeconds(10))
            // Each webhook is sent once, to this address and no other.
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddSingleton(new WebhookTarget(webhookAddress, webhookSecret)).AddSingleton<WebhookSignal>().AddHostedService<WebhookSender>();
        return services.AddScoped<SimulatedBank>().AddScoped<BankControl>();
    }

    /// <summary>Applies the bank's migrations. Throws if one fails, so the app never starts half-ready.</summary>
    public static async Task MigrateBankSimulatorAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BankSimulatorDbContext>().Database.MigrateAsync();
    }

    /// <param name="endpoints">Where the addresses are added.</param>
    /// <param name="adminRole">The only role that may use the control API.</param>
    public static void MapBankSimulatorEndpoints(this IEndpointRouteBuilder endpoints, string adminRole)
    {
        BankEndpoints.Map(endpoints);
        ControlEndpoints.Map(endpoints, adminRole);
    }
}
