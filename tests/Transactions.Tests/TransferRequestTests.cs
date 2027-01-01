namespace EWallet.Transactions.Tests;

public sealed class TransferRequestTests
{
    [Theory(DisplayName = "AU-08: the recipient's phone number is accepted in three forms")]
    [InlineData("01012345678")]
    [InlineData("+201012345678")]
    [InlineData("00201012345678")]
    public void Accepted_phone_number(string phoneNumber)
    {
        Assert.Empty(new TransferRequest(phoneNumber, 100).FindErrors());
    }

    [Theory(DisplayName = "TDR-018: every missing or wrong field of a transfer is named at once")]
    [InlineData(null, null)]
    [InlineData("01312345678", 99L)]
    [InlineData("", 0L)]
    public void Names_every_wrong_field(string? phoneNumber, long? amountMinor)
    {
        Assert.Equal(["amountMinor", "phoneNumber"], new TransferRequest(phoneNumber, amountMinor).FindErrors().Keys.Order());
    }
}
