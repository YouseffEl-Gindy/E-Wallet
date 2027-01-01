namespace EWallet.Ledger.Tests;

public sealed class AccountTests
{
    [Theory(DisplayName = "BR-12: a customer can spend up to the available balance, and not one piaster more")]
    [InlineData(10000, 0, 10000, true)]
    [InlineData(10000, 0, 10001, false)]
    [InlineData(10000, 7000, 3000, true)]
    [InlineData(10000, 7000, 3001, false)]
    [InlineData(10000, 10000, 1, false)]
    [InlineData(0, 0, 1, false)]
    public void Customer_spends_only_what_is_available(long balance, long held, long amount, bool covered)
    {
        var account = new Account { Kind = AccountKind.Liability, Balance = balance, HeldAmount = held };

        Assert.Equal(covered, account.Covers(amount));
    }

    [Fact(DisplayName = "TDR-005: the available balance limits only customers, not the company's bank account")]
    public void Bank_account_has_no_limit()
    {
        Assert.True(new Account { Kind = AccountKind.Asset, Balance = 0 }.Covers(1));
    }
}
