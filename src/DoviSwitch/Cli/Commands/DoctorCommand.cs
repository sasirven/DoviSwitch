using DoviSwitch.Core.Display;
using DoviSwitch.Core.Tracing;
using DoviSwitch.Core.Watching;
using DoviSwitch.Storage;

namespace DoviSwitch.Cli.Commands;

/// <summary>Checks everything the watcher needs and shows which monitors DoviSwitch switches.</summary>
internal sealed class DoctorCommand(
    IDisplay display,
    ITraceAccessProbe traceAccessProbe,
    IAutostart autostart,
    RegistryConfigStore configStore,
    string logFile,
    string singleInstanceName,
    TextWriter output) : ICommand
{
    public string Syntax => "doctor";

    public string Description => "check the setup and list the monitors";

    /// <inheritdoc />
    public bool CanHandle(IReadOnlyList<string> args)
    {
        return args is ["doctor"];
    }

    /// <summary>Prints one line per check, then the monitors and where DoviSwitch keeps its settings and log.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>0 when the watcher can work, 1 otherwise.</returns>
    public int Execute(IReadOnlyList<string> args)
    {
        var canTrace = traceAccessProbe.CanStartSession();
        Report(
            canTrace ? Status.Ok : Status.Fail,
            "etw trace access",
            canTrace ? "ready" : "access denied: add your user to 'Performance Log Users' (S-1-5-32-559)");
        var monitors = display.GetMonitors();
        var targeted = MonitorSelector.Select(monitors, configStore.Load().Monitors);
        ReportTargetedMonitors(monitors, targeted);
        ReportWatcher();
        ReportAutostart();
        ListMonitors(monitors, targeted);
        output.WriteLine($"settings: {configStore.Location}");
        output.WriteLine($"log: {logFile}");
        return canTrace && targeted.Count > 0 ? 0 : 1;
    }

    private void ReportTargetedMonitors(IReadOnlyList<MonitorInfo> monitors, IReadOnlyList<MonitorInfo> targeted)
    {
        if (targeted.Count > 0)
            Report(Status.Ok, "dolby vision monitors", string.Join(", ", targeted.Select(monitor => monitor.Name)));
        else if (monitors.Any(monitor => monitor.Flavor is not null))
            Report(Status.Fail, "dolby vision monitors", "none matches the 'monitors' setting");
        else
            Report(Status.Fail, "dolby vision monitors", "none reported by Windows (needs Windows 11 24H2 and a Dolby Vision monitor)");
    }

    private void ReportWatcher()
    {
        var isRunning = Mutex.TryOpenExisting(singleInstanceName, out var watcherMutex);
        watcherMutex?.Dispose();
        Report(
            isRunning ? Status.Ok : Status.Warn,
            "watcher",
            isRunning ? "running" : "not running: run 'doviswitch watch' or sign in again");
    }

    private void ReportAutostart()
    {
        var isEnabled = autostart.IsEnabled;
        Report(
            isEnabled ? Status.Ok : Status.Warn,
            "autostart",
            isEnabled ? "registered" : "not registered: run 'doviswitch watch install'");
    }

    private void Report(Status status, string check, string detail)
    {
        output.WriteLine($"[{status switch { Status.Ok => " OK ", Status.Warn => "WARN", _ => "FAIL" }}] {check}: {detail}");
    }

    private void ListMonitors(IReadOnlyList<MonitorInfo> monitors, IReadOnlyList<MonitorInfo> targeted)
    {
        output.WriteLine("monitors (* = switched by DoviSwitch):");
        foreach (var monitor in monitors)
        {
            var marker = targeted.Contains(monitor) ? '*' : ' ';
            output.WriteLine($"  {marker} {monitor.Name,-20} {monitor.Flavor?.ToString() ?? "no Dolby Vision support"}");
        }
    }

    private enum Status
    {
        Ok,
        Warn,
        Fail,
    }
}
