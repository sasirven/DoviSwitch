using DoviSwitch.Cli.Commands;
using DoviSwitch.Storage;

namespace DoviSwitch.Tests.Cli;

internal sealed class DoctorCommandTests : IDisposable
{
    private const string LogFile = @"C:\Users\me\AppData\Roaming\DoviSwitch\doviswitch.log";
    private const string DoctorCommandName = "doctor";

    private readonly IAutostartMock autostart = IAutostart.Mock();
    private readonly TemporaryRegistryKey settingsKey = new();
    private readonly StringWriter output = new();
    private readonly string singleInstanceName = "DoviSwitch.Tests.Doctor." + Guid.NewGuid().ToString("N");
    private readonly RegistryConfigStore store;
    private readonly ITraceAccessProbeMock traceAccess = ITraceAccessProbe.Mock();

    private readonly FakeDisplay display = new(
        new MonitorInfo("a", "PG32UCDM", HdrFlavor.Hdr10),
        new MonitorInfo("b", "Office", Flavor: null));

    public DoctorCommandTests()
    {
        store = new RegistryConfigStore(settingsKey.Path);
        traceAccess.CanStartSession().Returns(value: true);
        autostart.IsEnabled.Returns(value: true);
    }

    public void Dispose()
    {
        settingsKey.Dispose();
        output.Dispose();
    }

    [Test]
    public async Task Usage_documents_the_handled_syntax()
    {
        var command = CreateCommand();

        await Assert.That(command.Syntax).IsEqualTo(DoctorCommandName);
        await Assert.That(command.Description).IsNotNullOrWhiteSpace();
    }

    [Test]
    [Arguments(new[] { DoctorCommandName }, true)]
    [Arguments(new[] { DoctorCommandName, "now" }, false)]
    public async Task Handles_doctor(string[] args, bool expected)
    {
        await Assert.That(CreateCommand().CanHandle(args)).IsEqualTo(expected);
    }

    [Test]
    public async Task Succeeds_when_every_check_passes_and_lists_monitors_and_files()
    {
        using var runningWatcher = new Mutex(initiallyOwned: false, singleInstanceName);

        var exitCode = CreateCommand().Execute([DoctorCommandName]);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output.ToString()).IsEqualTo(string.Join(
            Environment.NewLine,
            "[ OK ] etw trace access: ready",
            "[ OK ] dolby vision monitors: PG32UCDM",
            "[ OK ] watcher: running",
            "[ OK ] autostart: registered",
            "monitors (* = switched by DoviSwitch):",
            "  * PG32UCDM             Hdr10",
            "    Office               no Dolby Vision support",
            $"settings: {store.Location}",
            $"log: {LogFile}",
            ""));
    }

    [Test]
    public async Task Warns_without_failing_when_the_watcher_neither_runs_nor_starts_at_logon()
    {
        autostart.IsEnabled.Returns(value: false);

        var exitCode = CreateCommand().Execute([DoctorCommandName]);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output.ToString()).Contains("[WARN] watcher: not running: run 'doviswitch watch' or sign in again");
        await Assert.That(output.ToString()).Contains("[WARN] autostart: not registered: run 'doviswitch watch install'");
    }

    [Test]
    public async Task Fails_without_trace_access()
    {
        traceAccess.CanStartSession().Returns(value: false);

        var exitCode = CreateCommand().Execute([DoctorCommandName]);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(output.ToString()).Contains(
            "[FAIL] etw trace access: access denied: add your user to 'Performance Log Users' (S-1-5-32-559)");
    }

    [Test]
    public async Task Fails_without_a_dolby_vision_monitor()
    {
        var exitCode = CreateCommand(new FakeDisplay(new MonitorInfo("b", "Office", Flavor: null))).Execute([DoctorCommandName]);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(output.ToString()).Contains(
            "[FAIL] dolby vision monitors: none reported by Windows (needs Windows 11 24H2 and a Dolby Vision monitor)");
    }

    [Test]
    public async Task Fails_when_the_monitors_setting_excludes_every_dolby_vision_monitor()
    {
        store.Save(new AppConfig { Monitors = ["LG TV"] });

        var exitCode = CreateCommand().Execute([DoctorCommandName]);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(output.ToString()).Contains("[FAIL] dolby vision monitors: none matches the 'monitors' setting");
        await Assert.That(output.ToString()).Contains("    PG32UCDM             Hdr10");
    }

    private DoctorCommand CreateCommand(IDisplay? otherDisplay = null)
    {
        return new DoctorCommand(
            otherDisplay ?? display,
            traceAccess.Object,
            autostart.Object,
            store,
            LogFile,
            singleInstanceName,
            output);
    }
}
