using DoviSwitch.Composition;
using DoviSwitch.Platform.Display;
using DoviSwitch.Storage;
using Microsoft.Win32;

namespace DoviSwitch.Tests.EndToEnd;

/// <summary>
///     The whole application through its composition root. Only the two external boundaries are faked: the Dolby Vision
///     plugin (a provider writing the plugin's ETW strings) and the screens (raw DisplayConfig packets). Requires
///     'Performance Log Users' membership, like the watcher.
/// </summary>
internal sealed class AppCompositionTests : IDisposable
{
    private const string DolbyVisionMonitorPath = @"\\?\DISPLAY#AUS32B4#DV";
    private const string OfficeMonitorPath = @"\\?\DISPLAY#ACR0610#SDR";
    private const string TestsKeyPath = @"Software\DoviSwitch.Tests";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly FakeDisplayConfigApi.Target dolbyVisionMonitor =
        new(new DisplayTarget(1, 1), DolbyVisionMonitorPath, "PG32UCDM", (uint)HdrFlavor.Hdr10);

    private readonly TemporaryDirectory dataDirectory = new();
    private readonly PluginTraceProvider plugin = new();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();
    private readonly CancellationTokenSource stopping = new();
    private readonly AppEnvironment environment;

    public AppCompositionTests()
    {
        var officeMonitor = new FakeDisplayConfigApi.Target(new DisplayTarget(1, 2), OfficeMonitorPath, "K272HUL", flavor: null);
        environment = new AppEnvironment(
            new AppPaths(dataDirectory.Path),
            new FakeDisplayConfigApi(dolbyVisionMonitor, officeMonitor),
            ExecutablePath: @"C:\Program Files\DoviSwitch\doviswitch.exe",
            output,
            error)
        {
            TraceProvider = plugin.Provider,
            TraceSessionName = EtwSessionNames.Unique(),
            ProbeSessionName = EtwSessionNames.Unique(),
            SingleInstanceName = EtwSessionNames.Unique(),
            AutostartRunKeyPath = $@"{TestsKeyPath}\{Guid.NewGuid():N}",
            ConfigKeyPath = $@"{TestsKeyPath}\{Guid.NewGuid():N}",
        };
    }

    private bool IsDolbyVisionMonitorInDolbyVision => dolbyVisionMonitor.Flavor == (uint)HdrFlavor.DolbyVision;

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(environment.AutostartRunKeyPath, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(environment.ConfigKeyPath, throwOnMissingSubKey: false);
        stopping.Dispose();
        plugin.Dispose();
        dataDirectory.Dispose();
        output.Dispose();
        error.Dispose();
    }

    [Test]
    public async Task Watch_switches_the_monitor_playing_dolby_vision_until_stopped()
    {
        var watching = StartWatch();

        await plugin.WriteUntilAsync(
            () => IsDolbyVisionMonitorInDolbyVision || watching.IsCompleted,
            TraceLines.StreamStart,
            TraceLines.MonitorChanged(DolbyVisionMonitorPath));
        var switchedWhilePlaying = IsDolbyVisionMonitorInDolbyVision;
        await stopping.CancelAsync();

        await Assert.That(await watching.WaitAsync(Timeout, CancellationToken.None)).IsEqualTo(0);
        await Assert.That(switchedWhilePlaying).IsTrue();
        await Assert.That(dolbyVisionMonitor.Flavor).IsEqualTo((uint)HdrFlavor.Hdr10);
    }

    [Test]
    public async Task Watch_restores_hdr10_as_soon_as_playback_moves_to_another_monitor()
    {
        var watching = StartWatch();
        await plugin.WriteUntilAsync(
            () => IsDolbyVisionMonitorInDolbyVision || watching.IsCompleted,
            TraceLines.StreamStart,
            TraceLines.MonitorChanged(DolbyVisionMonitorPath));

        await plugin.WriteUntilAsync(
            () => !IsDolbyVisionMonitorInDolbyVision || watching.IsCompleted,
            TraceLines.MonitorChanged(OfficeMonitorPath));
        var isStillWatching = !watching.IsCompleted;
        var flavorAfterMove = dolbyVisionMonitor.Flavor;
        await stopping.CancelAsync();
        await watching.WaitAsync(Timeout, CancellationToken.None);

        await Assert.That(isStillWatching).IsTrue();
        await Assert.That(flavorAfterMove).IsEqualTo((uint)HdrFlavor.Hdr10);
    }

    private Task<int> StartWatch()
    {
        return Task.Run(() => AppComposition.Run(["watch"], environment, stopping.Token), CancellationToken.None);
    }

    [Test]
    public async Task Watch_restores_a_monitor_left_in_dolby_vision_by_a_killed_watcher()
    {
        dolbyVisionMonitor.Flavor = (uint)HdrFlavor.DolbyVision;
        await stopping.CancelAsync();

        var exitCode = AppComposition.Run(["watch"], environment, stopping.Token);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(dolbyVisionMonitor.Flavor).IsEqualTo((uint)HdrFlavor.Hdr10);
    }

    [Test]
    [Arguments("--verbose dv on", "PG32UCDM: DolbyVision")]
    [Arguments("doctor", "[ OK ] etw trace access: ready")]
    [Arguments("doctor", "* PG32UCDM             Hdr10")]
    [Arguments("config set monitors PG32", "monitors = PG32")]
    [Arguments("watch install", "Watcher will start at logon")]
    public async Task Commands_run_against_the_real_stores_registry_and_trace_access(string commandLine, string expectedOutput)
    {
        var exitCode = AppComposition.Run(commandLine.Split(' '), environment, stopping.Token);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output.ToString()).Contains(expectedOutput, StringComparison.Ordinal);
        await Assert.That(error.ToString()).IsEmpty();
    }

    [Test]
    public async Task Prints_usage_for_every_command_when_invoked_without_arguments()
    {
        var exitCode = AppComposition.Run([], environment, stopping.Token);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(error.ToString()).IsEmpty();
        var usage = output.ToString();
        await Assert.That(usage).Contains("doviswitch doctor", StringComparison.Ordinal);
        await Assert.That(usage).Contains("doviswitch dv on|off", StringComparison.Ordinal);
        await Assert.That(usage).Contains("doviswitch watch ", StringComparison.Ordinal);
        await Assert.That(usage).Contains("doviswitch watch install|uninstall", StringComparison.Ordinal);
        await Assert.That(usage).Contains("doviswitch config set monitors [a,b]", StringComparison.Ordinal);
    }
}
