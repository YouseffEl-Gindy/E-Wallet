namespace EWallet.Ledger.Tests;

public sealed class FailsOnPurposeTests
{
    [Fact(DisplayName = "T001-AC-12: fails on purpose, to prove that GitHub blocks the merge")]
    public void Fails_on_purpose() => Assert.Fail("This is expected.");
}
