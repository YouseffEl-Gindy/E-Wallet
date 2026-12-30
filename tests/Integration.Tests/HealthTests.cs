using System.Net;

namespace EWallet.Integration.Tests;

public sealed class HealthTests
{
    [Fact(DisplayName = "T001-AC-07: /health answers 200 Healthy without a login when the database can be reached")]
    public async Task Healthy_when_the_database_answers()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new WalletApp(database.ConnectionString);

        using var response = await app.CreateClient().GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact(DisplayName = "T001-AC-08: /health answers 503 Unhealthy, with no details, when the database can't be reached")]
    public async Task Unhealthy_without_details_when_the_database_is_gone()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var app = new WalletApp(database.ConnectionString);
        var client = app.CreateClient();
        await database.DropAsync();

        using var response = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
