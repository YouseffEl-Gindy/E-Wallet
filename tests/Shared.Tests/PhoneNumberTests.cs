namespace EWallet.Shared.Tests;

/// <summary>PRD-007 AU-08: an Egyptian mobile number, always saved as 01XXXXXXXXX.</summary>
public sealed class PhoneNumberTests
{
    [Theory(DisplayName = "T004-AC-03: the same number in all three forms gives one standard form")]
    [InlineData("01012345678", "01012345678")]
    [InlineData("+201012345678", "01012345678")]
    [InlineData("00201012345678", "01012345678")]
    [InlineData("01112345678", "01112345678")]
    [InlineData("01212345678", "01212345678")]
    [InlineData("01512345678", "01512345678")]
    public void Accepted_forms(string input, string standard)
    {
        Assert.Equal(standard, PhoneNumber.Normalize(input));
    }

    [Theory(DisplayName = "T004-AC-04: a number in any other form is refused")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0101234567")]
    [InlineData("010123456789")]
    [InlineData("+20101234567")]
    [InlineData("+2010123456789")]
    [InlineData("0020101234567")]
    [InlineData("0101234567a")]
    [InlineData("01312345678")]
    [InlineData("01412345678")]
    [InlineData("+201312345678")]
    [InlineData("201012345678")]
    [InlineData("+2001012345678")]
    [InlineData("1012345678")]
    [InlineData("010 1234 5678")]
    [InlineData(" 01012345678")]
    [InlineData("01012345678\n")]
    [InlineData("٠١٠١٢٣٤٥٦٧٨")]
    [InlineData("0101234567٨")]
    public void Refused_forms(string? input)
    {
        Assert.Null(PhoneNumber.Normalize(input));
    }
}
