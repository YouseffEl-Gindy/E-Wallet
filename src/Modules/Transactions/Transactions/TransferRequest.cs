namespace EWallet.Transactions;

/// <summary>Who gets the money, and how much. The sender isn't here: it is always the logged-in customer (TDR-013).</summary>
internal sealed record TransferRequest(string? PhoneNumber, long? AmountMinor)
{
    /// <summary>What is wrong with each field, by its JSON name. Empty if everything is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (Shared.PhoneNumber.Normalize(PhoneNumber) is null)
        {
            errors["phoneNumber"] = [Shared.PhoneNumber.WrongNumberMessage];
        }

        if (!AmountLimits.Accepts(AmountMinor))
        {
            errors["amountMinor"] = [AmountLimits.Message];
        }

        return errors;
    }
}
