using DoviSwitch.Config;
using DoviSwitch.Core.Display;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Core.Watching;

/// <summary>
///     Keeps a monitor in Dolby Vision while at least one playback process renders Dolby Vision on it, and puts it
///     back to HDR10 when the last one stops, exits, or moves away. Callers must serialize access.
/// </summary>
internal sealed partial class WatchEngine(
    IDisplay display,
    AppConfig config,
    ILogger<WatchEngine> logger)
{
    private readonly Dictionary<uint, Playback> playbacks = [];

    // Monitor key -> name of every monitor this engine switched to Dolby Vision.
    private readonly Dictionary<string, string> switched = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Puts the selected monitors that are still in Dolby Vision back to HDR10, which undoes a previous run that was
    ///     killed while a monitor was switched.
    /// </summary>
    public void ResetDolbyVisionMonitors()
    {
        var leftovers = MonitorSelector.Select(display.GetMonitors(), config.Monitors)
            .Where(monitor => monitor.Flavor == HdrFlavor.DolbyVision)
            .ToList();
        if (leftovers.Count == 0)
            return;

        LogResetting(logger);
        foreach (var monitor in leftovers)
            TrySetFlavor(monitor, HdrFlavor.Hdr10);
    }

    /// <summary>Records the monitor that now renders the playback of <paramref name="processId" />.</summary>
    /// <param name="processId">Process that plays the video.</param>
    /// <param name="monitorKey">Key of the monitor the video is now on; <see cref="string.Empty" /> means unknown.</param>
    public void Move(uint processId, string monitorKey)
    {
        var playback = GetOrAddPlayback(processId);
        if (string.Equals(playback.MonitorKey, monitorKey, StringComparison.OrdinalIgnoreCase))
            return;

        playback.MonitorKey = monitorKey;
        if (playback.IsDolbyVision)
            SyncMonitors();
    }

    /// <summary>Marks the playback of <paramref name="processId" /> as rendering Dolby Vision.</summary>
    /// <param name="processId">Process that plays the video.</param>
    public void Activate(uint processId)
    {
        var playback = GetOrAddPlayback(processId);
        if (playback.IsDolbyVision)
            return;

        playback.IsDolbyVision = true;
        SyncMonitors();
    }

    private Playback GetOrAddPlayback(uint processId)
    {
        if (playbacks.TryGetValue(processId, out var playback))
            return playback;

        playback = new Playback();
        playbacks[processId] = playback;
        return playback;
    }

    /// <summary>Marks the playback of <paramref name="processId" /> as stopped while remembering its monitor.</summary>
    /// <param name="processId">Process whose Dolby Vision stream stopped.</param>
    public void Deactivate(uint processId)
    {
        if (!playbacks.TryGetValue(processId, out var playback) || !playback.IsDolbyVision)
            return;

        playback.IsDolbyVision = false;
        SyncMonitors();
    }

    /// <summary>Forgets <paramref name="processId" /> after it exited and restores the monitors it no longer needs.</summary>
    /// <param name="processId">Process that exited.</param>
    public void Close(uint processId)
    {
        if (playbacks.Remove(processId, out var playback) && playback.IsDolbyVision)
            SyncMonitors();
    }

    private void SyncMonitors()
    {
        var monitors = display.GetMonitors();
        var wanted = FindMonitorsWantingDolbyVision(monitors);
        RestoreMonitorsNoLongerWanted(wanted, monitors);
        foreach (var monitor in wanted)
            SwitchToDolbyVision(monitor);
    }

    private List<MonitorInfo> FindMonitorsWantingDolbyVision(IReadOnlyList<MonitorInfo> monitors)
    {
        var capable = MonitorSelector.Select(monitors, config.Monitors);
        return
        [
            .. playbacks.Values
                .Where(playback => playback.IsDolbyVision)
                .SelectMany(playback => SelectPlaybackMonitors(capable, playback.MonitorKey))
                .DistinctBy(monitor => monitor.Key, StringComparer.OrdinalIgnoreCase),
        ];
    }

    private static IEnumerable<MonitorInfo> SelectPlaybackMonitors(IReadOnlyList<MonitorInfo> capable, string monitorKey)
    {
        // Until the renderer reports its monitor, every capable monitor may be the one showing the playback.
        return monitorKey.Length == 0
            ? capable
            : capable.Where(monitor => string.Equals(monitor.Key, monitorKey, StringComparison.OrdinalIgnoreCase));
    }

    private void RestoreMonitorsNoLongerWanted(List<MonitorInfo> wanted, IReadOnlyList<MonitorInfo> monitors)
    {
        var unwanted = switched
            .Where(entry => !wanted.Exists(monitor => string.Equals(monitor.Key, entry.Key, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        foreach (var (key, name) in unwanted)
        {
            switched.Remove(key);
            RestoreHdr10(key, name, monitors);
        }
    }

    private void SwitchToDolbyVision(MonitorInfo monitor)
    {
        if (monitor.Flavor != HdrFlavor.Hdr10 || switched.ContainsKey(monitor.Key))
            return;

        if (TrySetFlavor(monitor, HdrFlavor.DolbyVision))
            switched[monitor.Key] = monitor.Name;
    }

    /// <summary>Restores every switched monitor when the watcher shuts down.</summary>
    public void CloseAll()
    {
        playbacks.Clear();
        if (switched.Count == 0)
            return;

        var monitors = display.GetMonitors();
        foreach (var (key, name) in switched)
            RestoreHdr10(key, name, monitors);

        switched.Clear();
    }

    private void RestoreHdr10(string key, string name, IReadOnlyList<MonitorInfo> monitors)
    {
        var monitor = monitors.FirstOrDefault(candidate =>
            string.Equals(candidate.Key, key, StringComparison.OrdinalIgnoreCase));
        if (monitor is null)
            LogMonitorMissing(logger, name);
        else
            TrySetFlavor(monitor, HdrFlavor.Hdr10);
    }

    private bool TrySetFlavor(MonitorInfo monitor, HdrFlavor flavor)
    {
        try
        {
            display.SetFlavor(monitor, flavor);
            return ConfirmFlavor(monitor, flavor);
        }
        catch (InvalidOperationException ex)
        {
            LogSetFailed(logger, monitor.Name, flavor, ex.Message);
            return false;
        }
    }

    private bool ConfirmFlavor(MonitorInfo monitor, HdrFlavor flavor)
    {
        var actual = display.GetFlavor(monitor);
        if (actual == flavor)
        {
            LogSwitched(logger, monitor.Name, flavor);
            return true;
        }

        LogMismatch(logger, monitor.Name, flavor, actual?.ToString() ?? "nothing");
        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Restoring HDR10 on monitors left in Dolby Vision")]
    private static partial void LogResetting(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cannot restore '{Monitor}': monitor not present")]
    private static partial void LogMonitorMissing(ILogger logger, string monitor);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Monitor}: {Flavor}")]
    private static partial void LogSwitched(ILogger logger, string monitor, HdrFlavor flavor);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Monitor}: requested {Flavor} but Windows reports {Actual}")]
    private static partial void LogMismatch(ILogger logger, string monitor, HdrFlavor flavor, string actual);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Monitor}: could not set {Flavor}: {Reason}")]
    private static partial void LogSetFailed(ILogger logger, string monitor, HdrFlavor flavor, string reason);

    private sealed class Playback
    {
        public string MonitorKey { get; set; } = "";

        public bool IsDolbyVision { get; set; }
    }
}
