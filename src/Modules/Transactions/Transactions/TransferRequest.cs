namespace EWallet.Transactions;

/// <summary>Who gets the money, and how much. The sender isn't here: it is always the logged-in customer (TDR-013).</summary>
internal sealed record TransferRequest(string? PhoneNumber, long? AmountMinor)
{
    /// <inheritdoc cref="OperationInput.FindErrors"/>
    public Dictionary<string, string[]> FindErrors() => OperationInput.FindErrors(PhoneNumber, AmountMinor);
}
