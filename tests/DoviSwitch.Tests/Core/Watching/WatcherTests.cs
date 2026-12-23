using Microsoft.Extensions.Logging;

namespace DoviSwitch.Tests.Core.Watching;

internal sealed class WatcherTests
{
    private const uint Player = 100;

    private static readonly MonitorInfo Left = new("left", "PG32UCDM", HdrFlavor.Hdr10);

    private readonly FakeDisplay display = new(Left);
    private readonly MockLogger logger = Mock.Logger(nameof(Watcher));

    [Test]
    public async Task Run_resets_leftovers_then_switches_while_traced_and_restores_when_stopped()
    {
        var leftByKilledRun = new FakeDisplay(Left with { Flavor = HdrFlavor.DolbyVision });
        var session = new ReplayTraceSession((Player, TraceLines.StreamStart));
        using var stopping = new CancellationTokenSource();
        var watcher = CreateWatcher(session);

        watcher.Run(new AppConfig(), leftByKilledRun, stopping.Token);

        await Assert.That(leftByKilledRun.Requests).IsEquivalentTo(
            [(Left.Key, HdrFlavor.Hdr10), (Left.Key, HdrFlavor.DolbyVision), (Left.Key, HdrFlavor.Hdr10)],
            CollectionOrdering.Matching);
        await Assert.That(session.ReceivedToken).IsEqualTo(stopping.Token);
        logger.VerifyLog(LogLevel.Information, "Watching Dolby Vision playback", Times.Once);
        logger.VerifyLog(LogLevel.Information, "Restoring HDR10 on monitors left in Dolby Vision", Times.Once);
    }

    [Test]
    public async Task Run_restores_switched_monitors_when_the_trace_session_fails()
    {
        var watcher = CreateWatcher(new FailingTraceSession());

        await Assert.That(() => watcher.Run(new AppConfig(), display, CancellationToken.None))
            .Throws<InvalidOperationException>();
        await Assert.That(display.Requests).IsEquivalentTo(
            [(Left.Key, HdrFlavor.DolbyVision), (Left.Key, HdrFlavor.Hdr10)],
            CollectionOrdering.Matching);
    }

    private Watcher CreateWatcher(ITraceSession session)
    {
        var loggerFactory = new SingleLoggerFactory(logger);
        return new Watcher(session, new RecordingProcessExitMonitor(), TimeProvider.System, loggerFactory);
    }

    private sealed class FailingTraceSession : ITraceSession
    {
        public void Run(TraceMessageHandler onMessage, CancellationToken cancellationToken)
        {
            onMessage(Player, TraceLines.StreamStart);
            throw new InvalidOperationException("ETW stopped");
        }
    }
}
