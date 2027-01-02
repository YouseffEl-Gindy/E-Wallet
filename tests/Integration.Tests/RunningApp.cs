using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

/// <summary>One started app with its own database, shared by the tests of one class.</summary>
public sealed class RunningApp : IAsyncLifetime
{
    private TestDatabase? _database;
    private WalletApp? _app;

    public MovableClock Clock { get; } = new();

    public LostCommit LostCommit { get; } = new();

    public FailingCleanup FailingCleanup { get; } = new();

    public TestDatabase Database => _database ?? throw new InvalidOperationException("The app isn't started.");

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _app = new WalletApp(Database.ConnectionString, clock: Clock) { LostCommit = LostCommit, FailingCleanup = FailingCleanup };
        _app.CreateClient();
    }

    /// <summary>A client without cookies or an antiforgery token.</summary>
    public HttpClient CreateClient() => _app?.CreateClient() ?? throw new InvalidOperationException("The app isn't started.");

    /// <inheritdoc cref="WalletApp.CreateBrowser"/>
    public HttpClient CreateBrowser() => _app?.CreateBrowser() ?? throw new InvalidOperationException("The app isn't started.");

    /// <summary>A new scope, like the one each request gets.</summary>
    public AsyncServiceScope CreateScope() => _app?.Services.CreateAsyncScope() ?? throw new InvalidOperationException("The app isn't started.");

    public async ValueTask DisposeAsync()
    {
        // xUnit also calls this when the start failed, so each part may be missing.
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }
}
