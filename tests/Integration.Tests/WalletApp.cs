using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EWallet.Integration.Tests;

/// <summary>Starts the real Host against the given database. With logs, it also records every line at every level.</summary>
internal sealed class WalletApp(string? connectionString, RecordedLogs? logs = null, TimeProvider? clock = null)
    : WebApplicationFactory<Program>
{
    public const string AdminName = "test-admin";

    public const string AdminPassword = "password-of-the-admin";

    /// <summary>Opens the addresses of the simulated bank.</summary>
    public const string BankKey = "key-of-the-bank";

    /// <summary>Signs the webhooks.</summary>
    public const string WebhookSecret = "secret-of-the-webhooks";

    public string? AdminNameSetting { get; init; } = AdminName;

    public LostCommit? LostCommit { get; init; }

    public FailingCleanup? FailingCleanup { get; init; }

    public string? AdminPasswordSetting { get; init; } = AdminPassword;

    public string? BankKeySetting { get; init; } = BankKey;

    /// <summary>Nobody listens there. A test that wants the webhooks gives the address of its <see cref="WebhookReceiver"/>.</summary>
    public string? WebhookUrlSetting { get; init; } = "http://127.0.0.1:9/webhook";

    public string? WebhookSecretSetting { get; init; } = WebhookSecret;

    /// <summary>A client that behaves like the web app in a new browser: it keeps the cookies and sends the antiforgery token.</summary>
    public HttpClient CreateBrowser() =>
        CreateDefaultClient(new Uri("https://localhost"), new AntiforgeryTokenHandler(), new CookieContainerHandler());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development", so the developer's own user secrets are never read by a test.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Wallet", connectionString ?? "");
        builder.UseSetting("Admin:UserName", AdminNameSetting ?? "");
        builder.UseSetting("Admin:Password", AdminPasswordSetting ?? "");
        builder.UseSetting("Bank:ApiKey", BankKeySetting ?? "");
        builder.UseSetting("Bank:WebhookUrl", WebhookUrlSetting ?? "");
        builder.UseSetting("Bank:WebhookSecret", WebhookSecretSetting ?? "");
        if (logs is not null)
        {
            builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(logs).AddFilter<RecordedLogs>(null, LogLevel.Trace));
        }

        if (LostCommit is not null)
        {
            builder.ConfigureTestServices(services => services.AddSingleton(LostCommit)
                .AddSingleton(typeof(IDbContextOptionsConfiguration<>), typeof(LostCommitConfiguration<>)));
        }

        if (FailingCleanup is not null)
        {
            builder.ConfigureTestServices(services => services.AddSingleton(FailingCleanup)
                .AddSingleton(typeof(IDbContextOptionsConfiguration<>), typeof(FailingCleanupConfiguration<>)));
        }

        if (clock is not null)
        {
            builder.ConfigureTestServices(services => services.AddSingleton(clock));
        }
    }
}
