namespace EWallet.Identity;

/// <summary>What a branch or an admin logs in with. A class and not a record, so the password is never printed by accident.</summary>
internal sealed class StaffLoginRequest
{
    /// <summary>A branch code, or the admin's user name.</summary>
    public string? UserName { get; init; }

    public string? Password { get; init; }

    /// <summary>What is wrong with each field, by its JSON name. It says nothing about whether the password is right.</summary>
    public Dictionary<string, string[]> FindErrors()
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(UserName))
        {
            errors["userName"] = ["Enter the branch code or the user name."];
        }

        if (string.IsNullOrEmpty(Password))
        {
            errors["password"] = [LoginRequest.MissingPassword];
        }

        return errors;
    }
}
