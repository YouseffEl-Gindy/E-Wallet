using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using EWallet.Host;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EWallet.Integration.Tests;

public sealed class HealthTimeoutTests
{
    [Fact(DisplayName = "T001-AC-08: the health check gives up after about 10 seconds when the server never answers")]
    public async Task Gives_up_when_the_server_never_answers()
    {
        // Accepts the connection but never says anything, like a server that hangs.
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        var port = ((IPEndPoint)silentServer.LocalEndpoint).Port;
        var check = new DatabaseHealthCheck($"Server=127.0.0.1,{port};Database=any;User ID=any;Password=any;Connect Timeout=25");
        var time = Stopwatch.StartNew();

        await Assert.ThrowsAsync<SqlException>(() =>
            check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken));

        Assert.InRange(time.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(15));
    }
}
