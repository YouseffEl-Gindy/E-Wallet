namespace EWallet.Identity;

/// <summary>What a customer logs in with. A class and not a record, so the password is never printed by accident.</summary>
internal sealed class LoginRequest
{
    public const string MissingPassword = "Enter the password.";

    public string? PhoneNumber { get; init; }

    public string? Password { get; init; }

    /// <summary>What is wrong with each field, by its JSON name. It says nothing about whether the password is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (Shared.PhoneNumber.Normalize(PhoneNumber) is null)
        {
            errors["phoneNumber"] = [Shared.PhoneNumber.WrongNumberMessage];
        }

        if (string.IsNullOrEmpty(Password))
        {
            errors["password"] = [MissingPassword];
        }

        return errors;
    }
}
