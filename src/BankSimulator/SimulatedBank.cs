using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace EWallet.BankSimulator;

/// <param name="Status">Approved, Pending or Failed.</param>
/// <param name="BankReference">The bank's own name for the request.</param>
internal sealed record BankAnswer(string Status, string BankReference);

/// <summary>What the wallet can ask the bank. Its answers come only from the chosen scenario (PRD-005 §2).</summary>
internal sealed class SimulatedBank(BankSimulatorDbContext database, WebhookSignal signal, TimeProvider time)
{
    private const int DuplicateKeyInIndex = 2601;

    /// <summary>Records the request and answers it. A reference that is already there only gets its current status (BS-06).</summary>
    /// <returns>Null if the bank is unavailable.</returns>
    public async Task<BankAnswer?> ReceiveAsync(
        Guid reference, BankRequestType type, long amountMinor, CancellationToken cancellationToken)
    {
        var settings = await ReadSettingsAsync(cancellationToken);
        if (settings.Scenario == Scenario.BankUnavailable)
        {
            return null;
        }

        if (await LookUpAsync(reference, cancellationToken) is { } earlier)
        {
            return earlier;
        }

        var now = time.GetUtcNow();
        var request = BankRequest.Receive(reference, type, amountMinor, settings, now);
        database.Requests.Add(request);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            return AnswerAt(request, now);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: DuplicateKeyInIndex })
        {
            // The same request arrived at the same moment, and the other one was faster.
            return await LookUpAsync(reference, cancellationToken);
        }
        finally
        {
            // Also after an error: when the caller leaves or the connection breaks, the request may be saved anyway.
            if (ScenarioRules.WithWebhook.Contains(request.Scenario))
            {
                signal.Set();
            }
        }
    }

    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken) =>
        (await ReadSettingsAsync(cancellationToken)).Scenario != Scenario.BankUnavailable;

    /// <returns>Null if the bank has no record of this reference.</returns>
    public async Task<BankAnswer?> LookUpAsync(Guid reference, CancellationToken cancellationToken) =>
        await database.Requests.AsNoTracking().SingleOrDefaultAsync(request => request.Reference == reference, cancellationToken) is { } found
            ? AnswerAt(found, time.GetUtcNow())
            : null;

    private static BankAnswer AnswerAt(BankRequest request, DateTimeOffset now) => new(request.StatusAt(now).ToString(), request.BankReference);

    private Task<SimulatorSettings> ReadSettingsAsync(CancellationToken cancellationToken) =>
        database.Settings.AsNoTracking().SingleAsync(cancellationToken);
}
