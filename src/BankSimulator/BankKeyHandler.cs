using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EWallet.BankSimulator;

internal sealed class BankKeyOptions : AuthenticationSchemeOptions
{
    public string Key { get; set; } = "";
}

/// <summary>
/// Lets in who sends the bank's secret key in the header "X-Api-Key" (TDR-017). It runs before the request is read, so
/// nobody else learns anything about the bank. Without the right key the answer is 401.
/// </summary>
internal sealed class BankKeyHandler(IOptionsMonitor<BankKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<BankKeyOptions>(options, logger, encoder)
{
    public const string SchemeName = "BankKey";

    private const string Header = "X-Api-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // The time doesn't tell how much of a wrong key was right. It can only tell its length, which is no help with a long one.
        var isRight = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(Request.Headers[Header].ToString()), Encoding.UTF8.GetBytes(Options.Key));
        return Task.FromResult(isRight
            ? AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(SchemeName)), SchemeName))
            : AuthenticateResult.NoResult());
    }
}
