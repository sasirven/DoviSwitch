using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace DoviSwitch.Tests.Core.Watching;

internal sealed class PlaybackTrackerTests
{
    private const uint Player = 100;
    private static readonly TimeSpan JustBeforeDebounce = PlaybackTracker.StopDebounceDelay - TimeSpan.FromMilliseconds(1);

    private static readonly MonitorInfo Left = new("left", "PG32UCDM", HdrFlavor.Hdr10);
    private static readonly MonitorInfo Right = new("right", "LG OLED", HdrFlavor.Hdr10);

    private readonly FakeDisplay display = new(Left, Right);

    private readonly MockLogger<PlaybackTracker> logger = Mock.Logger<PlaybackTracker>();
    private readonly RecordingProcessExitMonitor processes = new();
    private readonly FakeTimeProvider time = new();

    [Test]
    public async Task Stream_start_switches_the_monitor_reported_by_the_player()
    {
        using var tracker = CreateTracker(time);

        tracker.OnTraceMessage(Player, TraceLines.MonitorChanged(Right.Key));
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);

        await Assert.That(display.FlavorOf(Right.Key)).IsEqualTo(HdrFlavor.DolbyVision);
        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.Hdr10);
        await Assert.That(processes.WatchRequests).IsEqualTo(1);
    }

    [Test]
    public async Task Unrelated_messages_neither_track_the_process_nor_switch()
    {
        using var tracker = CreateTracker(time);

        tracker.OnTraceMessage(Player, TraceLines.Unrelated);

        await Assert.That(processes.WatchRequests).IsEqualTo(0);
        await Assert.That(display.Requests).IsEmpty();
    }

    [Test]
    public async Task A_process_that_cannot_be_watched_is_ignored_and_retried_on_its_next_message()
    {
        processes.AcceptsProcesses = false;
        using var tracker = CreateTracker(time);

        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);

        await Assert.That(processes.WatchRequests).IsEqualTo(2);
        await Assert.That(display.Requests).IsEmpty();
    }

    [Test]
    public async Task Stream_end_restores_hdr10_only_after_the_debounce_delay()
    {
        using var tracker = CreateTracker(time);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);

        time.Advance(JustBeforeDebounce);
        var flavorDuringDebounce = display.FlavorOf(Left.Key);
        time.Advance(TimeSpan.FromMilliseconds(1));

        await Assert.That(flavorDuringDebounce).IsEqualTo(HdrFlavor.DolbyVision);
        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.Hdr10);
    }

    [Test]
    public async Task A_new_episode_within_the_debounce_delay_keeps_dolby_vision()
    {
        using var tracker = CreateTracker(time);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);

        time.Advance(JustBeforeDebounce);
        tracker.OnTraceMessage(Player, TraceLines.OutputTypeSet);
        time.Advance(PlaybackTracker.StopDebounceDelay);

        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.DolbyVision);
    }

    [Test]
    public async Task A_repeated_stream_end_restarts_the_debounce_delay()
    {
        using var tracker = CreateTracker(time);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);

        time.Advance(JustBeforeDebounce);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);
        time.Advance(JustBeforeDebounce);

        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.DolbyVision);
    }

    [Test]
    public async Task Process_exit_restores_hdr10_immediately_and_cancels_the_debounce()
    {
        using var tracker = CreateTracker(time);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);

        processes.Exit(Player);
        var flavorAtExit = display.FlavorOf(Left.Key);
        var requestsAtExit = display.Requests.Count;
        time.Advance(PlaybackTracker.StopDebounceDelay);

        await Assert.That(flavorAtExit).IsEqualTo(HdrFlavor.Hdr10);
        await Assert.That(display.Requests).Count().IsEqualTo(requestsAtExit);
        logger.VerifyLog(LogLevel.Information, "Process 100 exited", Times.Once);
    }

    [Test]
    public async Task Dispose_restores_every_monitor_and_ignores_later_exits_and_timers()
    {
        var tracker = CreateTracker(time);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);

        tracker.Dispose();
        var flavorAtDispose = display.FlavorOf(Left.Key);
        var requestsAtDispose = display.Requests.Count;
        processes.Exit(Player);
        time.Advance(PlaybackTracker.StopDebounceDelay);

        await Assert.That(flavorAtDispose).IsEqualTo(HdrFlavor.Hdr10);
        await Assert.That(display.Requests).Count().IsEqualTo(requestsAtDispose);
        logger.VerifyNoLogs();
    }

    [Test]
    public async Task A_timer_callback_that_was_superseded_cancelled_or_already_completed_is_ignored()
    {
        var manualTime = new ManualTimeProvider();
        using var tracker = CreateTracker(manualTime);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);
        tracker.OnTraceMessage(Player, TraceLines.StreamStart);
        tracker.OnTraceMessage(Player, TraceLines.StreamEnd);

        manualTime.TimerCallbacks[0]();
        manualTime.TimerCallbacks[1]();
        var flavorAfterStaleCallbacks = display.FlavorOf(Left.Key);
        manualTime.TimerCallbacks[2]();
        var flavorAfterStop = display.FlavorOf(Left.Key);
        var requestsAfterStop = display.Requests.Count;
        manualTime.TimerCallbacks[2]();

        await Assert.That(flavorAfterStaleCallbacks).IsEqualTo(HdrFlavor.DolbyVision);
        await Assert.That(flavorAfterStop).IsEqualTo(HdrFlavor.Hdr10);
        await Assert.That(display.Requests).Count().IsEqualTo(requestsAfterStop);
    }

    private PlaybackTracker CreateTracker(TimeProvider timeProvider)
    {
        var engine = new WatchEngine(display, new AppConfig(), Mock.Logger<WatchEngine>());
        return new PlaybackTracker(engine, processes, timeProvider, logger);
    }
}
