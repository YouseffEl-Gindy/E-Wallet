namespace EWallet.Identity.Tests;

public sealed class SignUpRequestTests
{
    [Fact(DisplayName = "AU-08 to AU-10: a valid sign-up has no errors")]
    public void Valid_request_has_no_errors()
    {
        Assert.Empty(Request().FindErrors());
    }

    [Theory(DisplayName = "T004-AC-04: a phone number in another form is an error of that field")]
    [InlineData("0101234567")]
    [InlineData("010123456789")]
    [InlineData("0101234567a")]
    [InlineData("01312345678")]
    [InlineData(null)]
    public void Wrong_phone_number(string? phoneNumber)
    {
        Assert.Equal(["phoneNumber"], Request(phoneNumber: phoneNumber).FindErrors().Keys);
    }

    [Theory(DisplayName = "T004-AC-06: a national ID that isn't exactly 14 digits is an error of that field")]
    [InlineData("2990101123456")]
    [InlineData("299010112345678")]
    [InlineData("2990101123456a")]
    [InlineData("2990101123456 ")]
    [InlineData("29901011234567\n")]
    [InlineData("2990101123456٧")]
    [InlineData("")]
    [InlineData(null)]
    public void Wrong_national_id(string? nationalId)
    {
        Assert.Equal(["nationalId"], Request(nationalId: nationalId).FindErrors().Keys);
    }

    [Theory(DisplayName = "T004-AC-07: a password shorter than 8 characters, or of only spaces, is an error of that field")]
    [InlineData("abcdefg")]
    [InlineData("        ")]
    [InlineData("\t\t\t\t\u00a0\u00a0\u00a0\u00a0")]
    [InlineData("")]
    [InlineData(null)]
    public void Wrong_password(string? password)
    {
        Assert.Equal(["password"], Request(password: password).FindErrors().Keys);
    }

    [Fact(DisplayName = "TDR-018: every wrong field is named at once")]
    public void Names_every_wrong_field()
    {
        Assert.Equal(["nationalId", "password", "phoneNumber"], new SignUpRequest().FindErrors().Keys.Order());
    }

    [Theory(DisplayName = "AU-10: any other password of 8 characters is accepted, also with spaces in it")]
    [InlineData("aaaaaaaa")]
    [InlineData("       a")]
    [InlineData("ابتثجحخد")]
    public void Accepted_password(string password)
    {
        Assert.Empty(Request(password: password).FindErrors());
    }

    private static SignUpRequest Request(
        string? phoneNumber = "01012345678", string? nationalId = "29901011234567", string? password = "abcdefgh") =>
        new() { PhoneNumber = phoneNumber, NationalId = nationalId, Password = password };
}
