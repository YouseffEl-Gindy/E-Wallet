namespace EWallet.BankSimulator;

/// <summary>What we chose. There is only one row, and it stays until we change it (PRD-005 §4).</summary>
internal sealed class SimulatorSettings
{
    public const int OnlyId = 1;
    public const int MinDelaySeconds = 0;
    public const int MaxDelaySeconds = 300;

    public int Id { get; init; } = OnlyId;

    public Scenario Scenario { get; set; } = Scenario.PendingThenApproved;

    /// <summary>How long a request stays Pending (PRD-005 §6).</summary>
    public int WebhookDelaySeconds { get; set; } = 5;
}
