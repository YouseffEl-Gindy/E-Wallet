namespace EWallet.Transactions.Tests;

public sealed class TopUpRequestTests
{
    [Theory(DisplayName = "T013-AC-10, BR-11: 1.00 to 50,000.00 EGP is accepted, in every form of the phone number")]
    [InlineData("01012345678", 100L)]
    [InlineData("+201012345678", 5_000_000L)]
    [InlineData("00201012345678", 10005L)]
    public void Accepted(string phoneNumber, long amountMinor)
    {
        Assert.Empty(new TopUpRequest(phoneNumber, amountMinor).FindErrors());
    }

    [Theory(DisplayName = "TDR-018: every missing or wrong field of a top-up is named at once")]
    [InlineData(null, null)]
    [InlineData("01312345678", 99L)]
    [InlineData("", 5_000_001L)]
    public void Names_every_wrong_field(string? phoneNumber, long? amountMinor)
    {
        Assert.Equal(["amountMinor", "phoneNumber"], new TopUpRequest(phoneNumber, amountMinor).FindErrors().Keys.Order());
    }
}
