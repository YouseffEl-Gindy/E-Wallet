using System.Text.RegularExpressions;

namespace EWallet.Shared;

/// <summary>An Egyptian mobile number (PRD-007 AU-08).</summary>
public static partial class PhoneNumber
{
    /// <summary>What to tell a person whose number isn't accepted.</summary>
    public const string WrongNumberMessage = "Enter an Egyptian mobile number, such as 01012345678.";

    /// <summary>
    /// The number in its one standard form, 01XXXXXXXXX, or null if it isn't an Egyptian mobile number. It is accepted
    /// with 0, +20 or 0020 in front.
    /// </summary>
    public static string? Normalize(string? input) =>
        input is not null && Accepted().Match(input) is { Success: true } match ? "0" + match.Groups["number"].Value : null;

    // [0-9] and not \d, which also accepts digits of other scripts, such as ٣. \z and not $, which allows a line break at the end.
    [GeneratedRegex(@"\A(0|\+20|0020)(?<number>1[0125][0-9]{8})\z")]
    private static partial Regex Accepted();
}
