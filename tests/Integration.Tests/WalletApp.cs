using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EWallet.Integration.Tests;

/// <summary>Starts the real Host against the given database.</summary>
internal sealed class WalletApp(string? connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development", so the developer's own user secrets are never read by a test.
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Wallet", connectionString ?? "");
    }
}
