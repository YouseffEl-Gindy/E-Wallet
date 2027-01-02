namespace EWallet.Transactions;

/// <summary>Whose wallet, and how much cash the customer gave. The branch isn't here: it is always the logged-in one (TDR-013).</summary>
internal sealed record TopUpRequest(string? PhoneNumber, long? AmountMinor)
{
    /// <inheritdoc cref="OperationInput.FindErrors"/>
    public Dictionary<string, string[]> FindErrors() => OperationInput.FindErrors(PhoneNumber, AmountMinor);
}
