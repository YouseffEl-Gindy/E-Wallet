namespace EWallet.BankSimulator;

/// <summary>How the bank answers. We choose it, and the request never changes it (PRD-005 §2 and §3).</summary>
internal enum Scenario
{
    Approve = 1,

    Fail = 2,

    PendingThenApproved = 3,

    PendingThenFailed = 4,

    /// <summary>Like <see cref="PendingThenApproved"/>, but the webhook is never delivered.</summary>
    WebhookFails = 5,

    /// <summary>Answers 503 to everything and records nothing, so no request ever has this scenario.</summary>
    BankUnavailable = 6,
}

internal static class ScenarioRules
{
    /// <summary>The ones that send their final status by webhook.</summary>
    public static readonly IReadOnlyList<Scenario> WithWebhook = [Scenario.PendingThenApproved, Scenario.PendingThenFailed];

    public static bool AnswersLater(this Scenario scenario) =>
        scenario is Scenario.PendingThenApproved or Scenario.PendingThenFailed or Scenario.WebhookFails;

    public static BankStatus FinalStatus(this Scenario scenario) => scenario switch
    {
        Scenario.Approve or Scenario.PendingThenApproved or Scenario.WebhookFails => BankStatus.Approved,
        Scenario.Fail or Scenario.PendingThenFailed => BankStatus.Failed,
        _ => throw new InvalidOperationException($"A request can't have the scenario {scenario}."),
    };
}
