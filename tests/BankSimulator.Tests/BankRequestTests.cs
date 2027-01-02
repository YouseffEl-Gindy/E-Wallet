namespace EWallet.BankSimulator.Tests;

public sealed class BankRequestTests
{
    private static readonly DateTimeOffset _received = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);

    [Theory(DisplayName = "AC-BS-01: each scenario has its own first and final status")]
    [InlineData("Approve", "Approved", "Approved")]
    [InlineData("Fail", "Failed", "Failed")]
    [InlineData("PendingThenApproved", "Pending", "Approved")]
    [InlineData("PendingThenFailed", "Pending", "Failed")]
    [InlineData("WebhookFails", "Pending", "Approved")]
    public void Status_of_each_scenario(string scenario, string first, string final)
    {
        var request = Receive(scenario, 300);

        Assert.Equal(first, request.StatusAt(_received).ToString());
        Assert.Equal(first, request.StatusAt(_received.AddSeconds(300)).ToString());
        Assert.Equal(final, request.StatusAt(_received.AddSeconds(300).AddTicks(1)).ToString());
    }

    [Fact(DisplayName = "AC-BS-10: with a delay of 0, the first answer is still Pending")]
    public void Delay_of_zero()
    {
        var request = Receive("PendingThenApproved", 0);

        Assert.Equal(BankStatus.Pending, request.StatusAt(_received));
        Assert.Equal(BankStatus.Approved, request.StatusAt(_received.AddTicks(1)));
    }

    [Theory(DisplayName = "T011 How 4: a status changed by hand stays, whatever the time says")]
    [InlineData("Approve", "Pending")]
    [InlineData("PendingThenApproved", "Failed")]
    public void Changed_status_stays(string scenario, string status)
    {
        var request = Receive(scenario, 5);
        request.ChangedStatus = Enum.Parse<BankStatus>(status);

        Assert.Equal(status, request.StatusAt(_received.AddSeconds(6)).ToString());
        Assert.Equal(status, request.StatusAt(_received.AddDays(7)).ToString());
    }

    [Fact(DisplayName = "PRD-005 §3: an unavailable bank records nothing, so such a request has no status")]
    public void Unavailable_bank_has_no_request()
    {
        Assert.Throws<InvalidOperationException>(() => Receive("BankUnavailable", 5).StatusAt(_received));
    }

    private static BankRequest Receive(string scenario, int seconds) => BankRequest.Receive(
        Guid.NewGuid(), BankRequestType.Deposit, 100,
        new() { Scenario = Enum.Parse<Scenario>(scenario), WebhookDelaySeconds = seconds }, _received);
}
