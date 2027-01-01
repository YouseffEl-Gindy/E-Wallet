namespace EWallet.Identity.Tests;

public sealed class LoginRequestTests
{
    [Theory(DisplayName = "TDR-018: a login with both fields has no errors. Whether the password is right is checked later")]
    [InlineData("01012345678", "abcdefgh")]
    [InlineData("+201012345678", "short")]
    [InlineData("00201012345678", " ")]
    public void Valid_request_has_no_errors(string phoneNumber, string password)
    {
        Assert.Empty(new LoginRequest { PhoneNumber = phoneNumber, Password = password }.FindErrors());
    }

    [Theory(DisplayName = "TDR-018: every missing or wrong field of a login is named at once")]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("01312345678", null)]
    [InlineData("branch-1", "")]
    public void Names_every_wrong_field(string? phoneNumber, string? password)
    {
        Assert.Equal(["password", "phoneNumber"], new LoginRequest { PhoneNumber = phoneNumber, Password = password }.FindErrors().Keys.Order());
    }
}
