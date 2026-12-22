using DoviSwitch.Cli.Commands;
using DoviSwitch.Storage;

namespace DoviSwitch.Tests.Cli;

internal sealed class WatchCommandTests : IDisposable
{
    private readonly TemporaryRegistryKey settingsKey = new();
    private readonly FakeDisplay display = new(new MonitorInfo("a", "PG32UCDM", HdrFlavor.Hdr10));
    private readonly StringWriter error = new();
    private readonly string singleInstanceName = "DoviSwitch.Tests.Watch." + Guid.NewGuid().ToString("N");

    public void Dispose()
    {
        settingsKey.Dispose();
        error.Dispose();
    }

    [Test]
    public async Task Usage_documents_the_handled_syntax()
    {
        var command = CreateCommand(new ReplayTraceSession());

        await Assert.That(command.Syntax).IsEqualTo("watch");
        await Assert.That(command.Description).IsNotNullOrWhiteSpace();
    }

    [Test]
    [Arguments(new[] { "watch" }, true)]
    [Arguments(new[] { "watch", "install" }, false)]
    public async Task Handles_watch(string[] args, bool expected)
    {
        await Assert.That(CreateCommand(new ReplayTraceSession()).CanHandle(args)).IsEqualTo(expected);
    }

    [Test]
    public async Task Runs_the_watcher_on_the_configured_display_until_stopped()
    {
        var exitCode = CreateCommand(new ReplayTraceSession((100, TraceLines.StreamStart))).Execute(["watch"]);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(display.Requests).IsEquivalentTo(
            [("a", HdrFlavor.DolbyVision), ("a", HdrFlavor.Hdr10)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Refuses_to_run_a_second_watcher()
    {
        using var runningWatcher = new Mutex(initiallyOwned: true, singleInstanceName, out _);
        var session = new ReplayTraceSession((100, TraceLines.StreamStart));

        var exitCode = CreateCommand(session).Execute(["watch"]);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(error.ToString()).IsEqualTo("The watcher is already running." + Environment.NewLine);
        await Assert.That(display.Requests).IsEmpty();
    }

    private WatchCommand CreateCommand(ITraceSession session)
    {
        var watcher = new Watcher(
            session,
            new RecordingProcessExitMonitor(),
            TimeProvider.System,
            new SingleLoggerFactory(Mock.Logger()));
        return new WatchCommand(
            new RegistryConfigStore(settingsKey.Path),
            display,
            watcher,
            error,
            singleInstanceName,
            CancellationToken.None);
    }
}
