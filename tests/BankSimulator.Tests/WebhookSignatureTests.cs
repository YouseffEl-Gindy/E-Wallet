using System.Text;

namespace EWallet.BankSimulator.Tests;

public sealed class WebhookSignatureTests
{
    private const string Body = """{"reference":"5f0c2a52-0000-4000-8000-000000000001","status":"Approved"}""";

    [Fact(DisplayName = "T012-AC-04: the signature is HMAC-SHA256, as in the published example (RFC 4231, test case 2)")]
    public void Published_example()
    {
        Assert.Equal(
            "5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843",
            Sign("what do ya want for nothing?", "Jefe"));
    }

    [Fact(DisplayName = "T012-AC-04: changing any one character of the body makes the signature wrong")]
    public void Changed_body()
    {
        var signature = Sign(Body, "secret");

        Assert.Equal(signature, Sign(Body, "secret"));
        Assert.All(Enumerable.Range(0, Body.Length), position =>
        {
            var changed = Body.ToCharArray();
            changed[position]++;
            Assert.NotEqual(signature, Sign(new string(changed), "secret"));
        });
    }

    [Fact(DisplayName = "T012-AC-04: another secret gives another signature")]
    public void Other_secret()
    {
        Assert.NotEqual(Sign(Body, "secret"), Sign(Body, "Secret"));
    }

    private static string Sign(string body, string secret) => WebhookSignature.Of(Encoding.UTF8.GetBytes(body), secret);
}
