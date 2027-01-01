namespace EWallet.Integration.Tests;

/// <summary>The real time, moved forward by a test that can't wait for hours.</summary>
public sealed class MovableClock : TimeProvider
{
    private TimeSpan _ahead;

    public void Move(TimeSpan time) => _ahead += time;

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _ahead;
}
