namespace EWallet.BankSimulator;

internal enum BankRequestType
{
    /// <summary>Money goes into the company's account: a top-up.</summary>
    Deposit = 1,

    /// <summary>Money leaves the company's account.</summary>
    Withdrawal = 2,
}

internal enum BankStatus
{
    Pending = 1,
    Approved = 2,
    Failed = 3,
}

/// <summary>How the one try to send a webhook ended.</summary>
internal enum WebhookResult
{
    Delivered = 1,

    /// <summary>The wallet answered, but not with a 2xx.</summary>
    ErrorAnswer = 2,

    /// <summary>No connection, or no answer in time.</summary>
    NoAnswer = 3,
}

/// <summary>One request in the bank's own records (BS-04).</summary>
internal sealed class BankRequest
{
    public long Id { get; init; }

    /// <summary>The wallet's ID of its transaction. Unique, so a repeated request is never processed twice (BS-06).</summary>
    public Guid Reference { get; init; }

    public BankRequestType Type { get; init; }

    public long AmountMinor { get; init; }

    /// <summary>The one that was chosen when the request arrived. A later choice doesn't touch it.</summary>
    public Scenario Scenario { get; init; }

    public DateTimeOffset ReceivedAt { get; init; }

    /// <summary>Until then the status is Pending. Empty when the scenario answers at once.</summary>
    public DateTimeOffset? FinalAt { get; init; }

    /// <summary>Set by an admin, and then it stays. Empty while nobody has changed the status.</summary>
    public BankStatus? ChangedStatus { get; set; }

    /// <summary>When the webhook was sent. Empty while it is waiting, and always when the scenario sends none.</summary>
    public DateTimeOffset? WebhookTriedAt { get; set; }

    /// <summary>Stays empty after a try if the app stopped in the middle of it, or if the result couldn't be saved.</summary>
    public WebhookResult? WebhookResult { get; set; }

    /// <summary>The bank's own name for the request.</summary>
    public string BankReference => $"BANK-{Id}";

    public static BankRequest Receive(Guid reference, BankRequestType type, long amountMinor, SimulatorSettings settings, DateTimeOffset now) => new()
    {
        Reference = reference,
        Type = type,
        AmountMinor = amountMinor,
        Scenario = settings.Scenario,
        ReceivedAt = now,
        FinalAt = settings.Scenario.AnswersLater() ? now.AddSeconds(settings.WebhookDelaySeconds) : null,
    };

    /// <summary>At the moment of <see cref="FinalAt"/> it is still Pending, so the first answer is Pending with a delay of 0 too.</summary>
    public BankStatus StatusAt(DateTimeOffset now) => ChangedStatus ?? (now <= FinalAt ? BankStatus.Pending : Scenario.FinalStatus());
}
