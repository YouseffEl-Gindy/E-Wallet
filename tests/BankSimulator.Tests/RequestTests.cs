namespace EWallet.BankSimulator.Tests;

public sealed class RequestTests
{
    private static readonly Guid _reference = Guid.NewGuid();

    [Theory(DisplayName = "TDR-010: a deposit and a withdrawal of any amount above 0 are accepted")]
    [InlineData("Deposit", 1)]
    [InlineData("Withdrawal", long.MaxValue)]
    public void Accepted_bank_request(string type, long amountMinor)
    {
        Assert.Empty(new NewBankRequest(_reference, type, amountMinor).FindErrors());
    }

    [Theory(DisplayName = "TDR-018: every missing or wrong field of a bank request is named at once")]
    [InlineData(null, null)]
    [InlineData("deposit", 0L)]
    [InlineData("1", -1L)]
    [InlineData("Deposit, Withdrawal", -1L)]
    public void Names_every_wrong_field(string? type, long? amountMinor)
    {
        Assert.Equal(["amountMinor", "reference", "type"], new NewBankRequest(null, type, amountMinor).FindErrors().Keys.Order());
        Assert.Equal(["amountMinor", "reference", "type"], new NewBankRequest(Guid.Empty, type, amountMinor).FindErrors().Keys.Order());
    }

    [Theory(DisplayName = "AC-BS-10: a delay from 0 to 300 seconds, or none, is accepted")]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(300)]
    public void Accepted_settings(int? seconds)
    {
        Assert.All(Enum.GetNames<Scenario>(), scenario => Assert.Empty(new ChooseSettingsRequest(scenario, seconds).FindErrors()));
    }

    [Theory(DisplayName = "AC-BS-10: a wrong delay and a wrong scenario are named at once")]
    [InlineData(null, -1)]
    [InlineData("3", 301)]
    [InlineData("Approve,Fail", int.MaxValue)]
    public void Names_wrong_settings(string? scenario, int seconds)
    {
        Assert.Equal(["scenario", "webhookDelaySeconds"], new ChooseSettingsRequest(scenario, seconds).FindErrors().Keys.Order());
    }
}
