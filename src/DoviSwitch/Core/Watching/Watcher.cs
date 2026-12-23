using DoviSwitch.Config;
using DoviSwitch.Core.Display;
using DoviSwitch.Core.Tracing;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Core.Watching;

/// <summary>Switches monitors to Dolby Vision while Dolby Vision playback is traced, until canceled.</summary>
internal sealed partial class Watcher(
    ITraceSession traceSession,
    IProcessExitMonitor processExitMonitor,
    TimeProvider time,
    ILoggerFactory loggerFactory)
{
    private readonly ILogger<Watcher> logger = loggerFactory.CreateLogger<Watcher>();

    /// <summary>
    ///     Resets monitors left in Dolby Vision by a killed run, blocks until <paramref name="cancellationToken" /> is
    ///     canceled, then restores every switched monitor.
    /// </summary>
    /// <param name="config">Settings that select the monitors and the stop delay.</param>
    /// <param name="display">Display used to read and switch the monitors.</param>
    /// <param name="cancellationToken">Stops the watcher.</param>
    /// <exception cref="InvalidOperationException">The trace session cannot be started.</exception>
    public void Run(AppConfig config, IDisplay display, CancellationToken cancellationToken)
    {
        var engine = new WatchEngine(display, config, loggerFactory.CreateLogger<WatchEngine>());
        engine.ResetDolbyVisionMonitors();
        using var tracker = new PlaybackTracker(
            engine,
            processExitMonitor,
            time,
            loggerFactory.CreateLogger<PlaybackTracker>());
        LogWatching(logger);
        traceSession.Run(tracker.OnTraceMessage, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Watching Dolby Vision playback")]
    private static partial void LogWatching(ILogger logger);
}
