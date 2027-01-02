using System.Security.Cryptography;
using System.Text;

namespace EWallet.BankSimulator;

/// <summary>Proves to the wallet that a webhook comes from the bank, and that nobody changed it on the way (TDR-010).</summary>
internal static class WebhookSignature
{
    /// <summary>HMAC-SHA256 of exactly these bytes, as 64 small hexadecimal characters.</summary>
    public static string Of(byte[] body, string secret) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));
}
