namespace EWallet.BankSimulator;

internal static class Choice
{
    /// <summary>The value with exactly this name, or null. Enum.TryParse alone would also accept "1" and "Approve, Fail".</summary>
    public static T? Read<T>(string? name)
        where T : struct, Enum =>
        name is not null && Enum.GetNames<T>().Contains(name) ? Enum.Parse<T>(name) : null;

    public static string[] WrongName<T>()
        where T : struct, Enum =>
        [$"Choose one of: {string.Join(", ", Enum.GetNames<T>())}."];
}
