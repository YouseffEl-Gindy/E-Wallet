namespace EWallet.Integration.Tests;

/// <summary>
/// The real time, moved forward by a test that can't wait for hours. A test that checks an exact moment stops it first. Then
/// only the test moves it, and a slow computer changes nothing. What waits with this clock wakes up by the same time.
/// </summary>
public sealed class MovableClock : TimeProvider
{
    private readonly Lock _lock = new();
    private TimeSpan _ahead;
    private DateTimeOffset? _stoppedAt;

    public void Stop()
    {
        lock (_lock)
        {
            _stoppedAt ??= base.GetUtcNow();
        }
    }

    public void Move(TimeSpan time)
    {
        lock (_lock)
        {
            _ahead += time;
        }
    }

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
        {
            return (_stoppedAt ?? base.GetUtcNow()) + _ahead;
        }
    }

    /// <summary>Only for waiting once, as Task.Delay does.</summary>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
        period == Timeout.InfiniteTimeSpan
            ? new OneTimer(this, () => callback(state), dueTime)
            : throw new NotSupportedException("The movable clock has no repeating timer yet.");

    /// <summary>Looks at the clock every few milliseconds, so it notices when a test moves it.</summary>
    private sealed class OneTimer : ITimer
    {
        private static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(5);

        private readonly Lock _lock = new();
        private readonly MovableClock _clock;
        private readonly Action _wakeUp;
        private readonly Timer _look;
        private DateTimeOffset? _dueAt;

        public OneTimer(MovableClock clock, Action wakeUp, TimeSpan dueTime)
        {
            _clock = clock;
            _wakeUp = wakeUp;
            _look = new Timer(_ => Look());
            Change(dueTime, Timeout.InfiniteTimeSpan);
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (_lock)
            {
                _dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : _clock.GetUtcNow() + dueTime;
                var pause = _dueAt is null ? Timeout.InfiniteTimeSpan : _pause;
                return _look.Change(pause, pause);
            }
        }

        public void Dispose() => _look.Dispose();

        public ValueTask DisposeAsync() => _look.DisposeAsync();

        private void Look()
        {
            lock (_lock)
            {
                if (_dueAt is null || _clock.GetUtcNow() < _dueAt)
                {
                    return;
                }

                _dueAt = null;
                _look.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }

            _wakeUp();
        }
    }
}
