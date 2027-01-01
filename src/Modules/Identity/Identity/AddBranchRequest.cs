using System.Text.RegularExpressions;

namespace EWallet.Identity;

/// <summary>What an admin fills in for a new branch. A class and not a record, so the password is never printed by accident.</summary>
internal sealed partial class AddBranchRequest
{
    public string? Code { get; init; }

    public string? Password { get; init; }

    /// <summary>What is wrong with each field, by its JSON name (PRD-007 AU-10 and AU-13). Empty if everything is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (Code is null || !AcceptedCode().IsMatch(Code))
        {
            errors["code"] = ["Enter 3 to 20 letters, digits or hyphens, with at least one letter."];
        }

        if (!PasswordRule.IsAccepted(Password))
        {
            errors["password"] = [PasswordRule.Message];
        }

        return errors;
    }

    // At least one letter, so that a code never looks like a phone number.
    [GeneratedRegex(@"\A(?=.*[A-Za-z])[A-Za-z0-9-]{3,20}\z")]
    private static partial Regex AcceptedCode();
}
