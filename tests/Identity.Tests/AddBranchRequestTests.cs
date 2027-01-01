namespace EWallet.Identity.Tests;

public sealed class AddBranchRequestTests
{
    [Theory(DisplayName = "AU-13: a branch code has 3 to 20 letters, digits or hyphens, with at least one letter")]
    [InlineData("abc")]
    [InlineData("12a")]
    [InlineData("Cairo-1")]
    [InlineData("--a")]
    [InlineData("abcdefghijklmnopqrst")]
    public void Accepted_code(string code)
    {
        Assert.Empty(new AddBranchRequest { Code = code, Password = "abcdefgh" }.FindErrors());
    }

    [Theory(DisplayName = "T006-AC-04: any other branch code is an error of that field")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstu")]
    [InlineData("123")]
    [InlineData("01012345678")]
    [InlineData("---")]
    [InlineData("cairo 1")]
    [InlineData(" cairo")]
    [InlineData("cairo\n")]
    [InlineData("cairo_1")]
    [InlineData("cairo/1")]
    [InlineData("القاهرة")]
    [InlineData("")]
    [InlineData(null)]
    public void Wrong_code(string? code)
    {
        Assert.Equal(["code"], new AddBranchRequest { Code = code, Password = "abcdefgh" }.FindErrors().Keys);
    }

    [Theory(DisplayName = "AU-10: a branch's password follows the same rule as a customer's")]
    [InlineData("abcdefg")]
    [InlineData("        ")]
    [InlineData(null)]
    public void Wrong_password(string? password)
    {
        Assert.Equal(["password"], new AddBranchRequest { Code = "cairo-1", Password = password }.FindErrors().Keys);
    }
}
