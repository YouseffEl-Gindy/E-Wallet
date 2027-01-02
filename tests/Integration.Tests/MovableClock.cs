namespace EWallet.Integration.Tests;

/// <summary>
/// The real time, moved forward by a test that can't wait for hours. A test that checks an exact moment stops it first. Then
/// only the test moves it, and a slow computer changes nothing.
/// </summary>
public sealed class MovableClock : TimeProvider
{
    private TimeSpan _ahead;
    private DateTimeOffset? _stoppedAt;

    public void Stop() => _stoppedAt ??= base.GetUtcNow();

    public void Move(TimeSpan time) => _ahead += time;

    public override DateTimeOffset GetUtcNow() => (_stoppedAt ?? base.GetUtcNow()) + _ahead;
}
