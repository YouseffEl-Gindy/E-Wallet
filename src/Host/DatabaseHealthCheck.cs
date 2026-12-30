using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace EWallet.Host;

/// <summary>
/// Healthy when the wallet database answers. If this throws, ASP.NET Core logs the error and reports
/// Unhealthy. The endpoint returns only the status word, never the error.
/// </summary>
internal sealed class DatabaseHealthCheck(string connectionString) : IHealthCheck
{
    // A health check reports the state now, so it doesn't use the app's long timeout or SqlClient's own retry.
    private readonly string _connectionString =
        new SqlConnectionStringBuilder(connectionString) { ConnectTimeout = 10, ConnectRetryCount = 0 }.ConnectionString;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT 1", connection);
        await command.ExecuteScalarAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
