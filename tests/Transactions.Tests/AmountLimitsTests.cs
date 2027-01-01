namespace EWallet.Transactions.Tests;

public sealed class AmountLimitsTests
{
    [Theory(DisplayName = "T007-AC-08, BR-11: 1.00 to 50,000.00 EGP is accepted, and one piaster outside is not")]
    [InlineData(100L, true)]
    [InlineData(101L, true)]
    [InlineData(4_999_999L, true)]
    [InlineData(5_000_000L, true)]
    [InlineData(99L, false)]
    [InlineData(5_000_001L, false)]
    [InlineData(0L, false)]
    [InlineData(-100L, false)]
    [InlineData(long.MaxValue, false)]
    [InlineData(long.MinValue, false)]
    [InlineData(null, false)]
    public void Limits(long? amountMinor, bool accepted)
    {
        Assert.Equal(accepted, AmountLimits.Accepts(amountMinor));
        Assert.Equal(accepted ? [] : ["amountMinor"], new TransferRequest("01012345678", amountMinor).FindErrors().Keys);
    }
}
