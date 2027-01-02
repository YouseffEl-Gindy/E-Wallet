using Microsoft.Data.SqlClient;

namespace EWallet.Integration.Tests;

internal static class SameMoment
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// Requests that only start together still run one after another by chance. So the table is locked for changes until the
    /// database says that every request waits for it. Then all of them go on at once.
    /// </summary>
    public static async Task<HttpResponseMessage[]> AtTheSameMomentAsync(
        this RunningApp app, string table, params Func<Task<HttpResponseMessage>>[] requests)
    {
        await using var connection = new SqlConnection(app.Database.ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(Cancellation);
        await using (var readLock = new SqlCommand($"SELECT COUNT(*) FROM {table} WITH (TABLOCK, HOLDLOCK)", connection, transaction))
        {
            await readLock.ExecuteScalarAsync(Cancellation);
        }

        var running = requests.Select(Task.Run).ToList();
        for (var attempt = 0; await CountWaitingAsync() < requests.Length; attempt++)
        {
            Assert.True(attempt < 200, "The requests didn't all reach the locked table.");
            await Task.Delay(50, Cancellation);
        }

        await transaction.RollbackAsync(Cancellation);
        return await Task.WhenAll(running);

        async Task<int> CountWaitingAsync() => int.Parse(Assert.Single(await app.Database.QueryAsync("""
            SELECT COUNT(DISTINCT request_session_id) FROM sys.dm_tran_locks
            WHERE request_status = 'WAIT' AND resource_database_id = DB_ID()
            """)));
    }
}
