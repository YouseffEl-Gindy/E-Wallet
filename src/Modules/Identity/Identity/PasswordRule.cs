namespace EWallet.Identity;

/// <summary>A new password has a minimum length, and not only spaces. There is no other rule (PRD-007 AU-10).</summary>
internal static class PasswordRule
{
    public const int MinLength = 8;

    public static readonly string Message = $"Enter at least {MinLength} characters, and not only spaces.";

    public static bool IsAccepted(string? password) => !string.IsNullOrWhiteSpace(password) && password.Length >= MinLength;
}
