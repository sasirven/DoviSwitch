namespace DoviSwitch.Tests.Support;

/// <summary>Captures timer callbacks so a test can fire them on demand, even after the timer was disposed.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    public List<Action> TimerCallbacks { get; } = [];

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        TimerCallbacks.Add(() => callback(state));
        return new InertTimer();
    }

    private sealed class InertTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            return true;
        }

        public void Dispose()
        {
            // Nothing scheduled.
        }

        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
