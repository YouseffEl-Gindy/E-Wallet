using Microsoft.EntityFrameworkCore;

namespace EWallet.BankSimulator;

internal sealed record SettingsResponse(string Scenario, int WebhookDelaySeconds);

/// <param name="Reference">The wallet's ID of its transaction.</param>
/// <param name="BankReference">The bank's own name for the request.</param>
/// <param name="Type">Deposit or Withdrawal.</param>
/// <param name="AmountMinor">In minor units.</param>
/// <param name="Status">Now: Approved, Pending or Failed.</param>
/// <param name="ReceivedAt">When the bank got it.</param>
internal sealed record BankRequestResponse(
    Guid Reference, string BankReference, string Type, long AmountMinor, string Status, DateTimeOffset ReceivedAt);

internal enum StatusChange
{
    Changed,
    NotFound,
    StillPending,
}

/// <summary>What an admin can choose and change (PRD-005 §4). It works under every scenario, also when the bank is unavailable.</summary>
internal sealed class BankControl(BankSimulatorDbContext database, TimeProvider time)
{
    private const int LatestCount = 20;

    public async Task<SettingsResponse> ReadSettingsAsync(CancellationToken cancellationToken) =>
        Describe(await database.Settings.AsNoTracking().SingleAsync(cancellationToken));

    /// <summary>For every following request. Without a delay, the one that was chosen before stays.</summary>
    public async Task<SettingsResponse> ChooseAsync(Scenario scenario, int? webhookDelaySeconds, CancellationToken cancellationToken)
    {
        var settings = await database.Settings.SingleAsync(cancellationToken);
        settings.Scenario = scenario;
        settings.WebhookDelaySeconds = webhookDelaySeconds ?? settings.WebhookDelaySeconds;
        await database.SaveChangesAsync(cancellationToken);
        return Describe(settings);
    }

    /// <summary>The latest requests, newest first.</summary>
    public async Task<IReadOnlyList<BankRequestResponse>> ListLatestAsync(CancellationToken cancellationToken)
    {
        var requests = await database.Requests.AsNoTracking()
            .OrderByDescending(request => request.Id).Take(LatestCount).ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        return [.. requests.Select(request => new BankRequestResponse(
            request.Reference, request.BankReference, request.Type.ToString(), request.AmountMinor, request.StatusAt(now).ToString(), request.ReceivedAt))];
    }

    /// <summary>Makes the bank's record differ from the wallet's, to try the reconciliation. Only for a request with a final status.</summary>
    public async Task<StatusChange> ChangeStatusAsync(Guid reference, BankStatus status, CancellationToken cancellationToken)
    {
        if (await database.Requests.SingleOrDefaultAsync(request => request.Reference == reference, cancellationToken) is not { } request)
        {
            return StatusChange.NotFound;
        }

        if (request.StatusAt(time.GetUtcNow()) == BankStatus.Pending)
        {
            return StatusChange.StillPending;
        }

        request.ChangedStatus = status;
        await database.SaveChangesAsync(cancellationToken);
        return StatusChange.Changed;
    }

    private static SettingsResponse Describe(SimulatorSettings settings) => new(settings.Scenario.ToString(), settings.WebhookDelaySeconds);
}
