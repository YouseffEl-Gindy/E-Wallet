namespace EWallet.Shared.Tests;

public sealed class MoneyTests
{
    [Theory(DisplayName = "T002-AC-01: minor units are shown as pounds and two digits of piasters")]
    [InlineData(10005, "100.05")]
    [InlineData(100, "1.00")]
    [InlineData(5, "0.05")]
    [InlineData(99, "0.99")]
    [InlineData(0, "0.00")]
    [InlineData(5_000_000, "50000.00")]
    [InlineData(-5, "-0.05")]
    [InlineData(-10005, "-100.05")]
    [InlineData(long.MaxValue, "92233720368547758.07")]
    [InlineData(long.MinValue, "-92233720368547758.08")]
    public void Shows_pounds_and_piasters(long amountMinor, string expected)
    {
        Assert.Equal(expected, new Money(amountMinor).ToString());
    }
}
