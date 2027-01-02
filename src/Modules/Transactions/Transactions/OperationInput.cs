namespace EWallet.Transactions;

/// <summary>The fields that every operation has: whose wallet, and how much.</summary>
internal static class OperationInput
{
    /// <summary>What is wrong with each field, by its JSON name. Empty if everything is right.</summary>
    public static Dictionary<string, string[]> FindErrors(string? phoneNumber, long? amountMinor)
    {
        var errors = new Dictionary<string, string[]>();
        if (Shared.PhoneNumber.Normalize(phoneNumber) is null)
        {
            errors["phoneNumber"] = [Shared.PhoneNumber.WrongNumberMessage];
        }

        if (!AmountLimits.Accepts(amountMinor))
        {
            errors["amountMinor"] = [AmountLimits.Message];
        }

        return errors;
    }
}
