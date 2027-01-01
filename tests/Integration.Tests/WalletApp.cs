using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace EWallet.Integration.Tests;

/// <summary>Starts the real Host against the given database. With logs, it also records every line at every level.</summary>
internal sealed class WalletApp(string? connectionString, RecordedLogs? logs = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development", so the developer's own user secrets are never read by a test.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Wallet", connectionString ?? "");
        if (logs is not null)
        {
            builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(logs).AddFilter<RecordedLogs>(null, LogLevel.Trace));
        }
    }
}
