namespace EWallet.Identity;

internal enum LogInResult
{
    LoggedIn,

    /// <summary>A wrong password, an unknown user name, or a user who must use the other login.</summary>
    WrongCredentials,

    /// <summary>5 wrong passwords, less than 15 minutes ago.</summary>
    Locked,

    /// <summary>The password was right, but an admin has disabled this branch.</summary>
    BranchDisabled,
}
