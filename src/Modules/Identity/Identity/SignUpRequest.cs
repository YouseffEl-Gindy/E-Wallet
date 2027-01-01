using EWallet.Shared;

namespace EWallet.Identity;

/// <summary>What a new customer fills in. A class and not a record, so the password is never printed by accident.</summary>
internal sealed class SignUpRequest
{
    public const int MinPasswordLength = 8;

    public const string WrongPhoneNumber = "Enter an Egyptian mobile number, such as 01012345678.";

    private const int NationalIdLength = 14;

    public string? PhoneNumber { get; init; }

    public string? NationalId { get; init; }

    public string? Password { get; init; }

    /// <summary>What is wrong with each field, by its JSON name (PRD-007 AU-08 to AU-10). Empty if everything is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (Shared.PhoneNumber.Normalize(PhoneNumber) is null)
        {
            errors["phoneNumber"] = [WrongPhoneNumber];
        }

        if (NationalId?.Length != NationalIdLength || !NationalId.All(char.IsAsciiDigit))
        {
            errors["nationalId"] = [$"Enter the {NationalIdLength} digits of the national ID number."];
        }

        if (string.IsNullOrWhiteSpace(Password) || Password.Length < MinPasswordLength)
        {
            errors["password"] = [$"Enter at least {MinPasswordLength} characters, and not only spaces."];
        }

        return errors;
    }
}
