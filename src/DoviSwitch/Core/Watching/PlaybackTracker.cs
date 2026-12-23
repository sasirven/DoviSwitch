using DoviSwitch.Core.Tracing;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Core.Watching;

/// <summary>
///     Turns Dolby Vision renderer trace messages into <see cref="WatchEngine" /> calls, one playback per process.
///     Switches immediately on stream start or monitor move, restores immediately on process exit, and debounces
///     end-of-stream so that an episode transition does not flicker the display.
/// </summary>
internal sealed partial class PlaybackTracker(
    WatchEngine engine,
    IProcessExitMonitor processExitMonitor,
    TimeProvider time,
    ILogger<PlaybackTracker> logger) : IDisposable
{
    public static readonly TimeSpan StopDebounceDelay = TimeSpan.FromSeconds(5);

    private readonly Lock gate = new();
    private readonly Dictionary<uint, PendingStop> pendingStops = [];
    private readonly HashSet<uint> trackedProcesses = [];
    private long stopSequence;

    /// <summary>Handles one trace message emitted by <paramref name="processId" />.</summary>
    /// <param name="processId">Process that rendered the video.</param>
    /// <param name="message">Plugin trace message; anything unrecognized is ignored.</param>
    public void OnTraceMessage(uint processId, ReadOnlySpan<char> message)
    {
        if (DoviTraceParser.Parse(message) is not { } traceEvent)
            return;

        lock (gate)
        {
            if (TryTrackProcess(processId))
                Apply(processId, traceEvent);
        }
    }

    private bool TryTrackProcess(uint processId)
    {
        if (!trackedProcesses.Add(processId))
            return true;

        if (processExitMonitor.TryWatch(processId, () => OnProcessExited(processId)))
            return true;

        trackedProcesses.Remove(processId);
        return false;
    }

    private void OnProcessExited(uint processId)
    {
        lock (gate)
        {
            if (!trackedProcesses.Remove(processId))
                return;

            CancelPendingStop(processId);
            engine.Close(processId);
            LogProcessExited(logger, processId);
        }
    }

    private void Apply(uint processId, DoviTraceEvent traceEvent)
    {
        switch (traceEvent.Kind)
        {
            case DoviEventKind.MonitorChanged:
                engine.Move(processId, traceEvent.MonitorKey);
                break;
            case DoviEventKind.StreamActive:
                CancelPendingStop(processId);
                engine.Activate(processId);
                break;
            default:
                ScheduleStop(processId);
                break;
        }
    }

    private void ScheduleStop(uint processId)
    {
        CancelPendingStop(processId);
        var sequence = ++stopSequence;
        var timer = time.CreateTimer(
            _ => CompletePendingStop(processId, sequence),
            state: null,
            StopDebounceDelay,
            Timeout.InfiniteTimeSpan);
        pendingStops[processId] = new PendingStop(sequence, timer);
    }

    private void CancelPendingStop(uint processId)
    {
        if (pendingStops.Remove(processId, out var pendingStop))
            pendingStop.Timer.Dispose();
    }

    private void CompletePendingStop(uint processId, long sequence)
    {
        lock (gate)
        {
            // A timer callback already in flight may race with a newer schedule or a cancellation.
            if (!pendingStops.TryGetValue(processId, out var pendingStop) || pendingStop.Sequence != sequence)
                return;

            pendingStops.Remove(processId);
            pendingStop.Timer.Dispose();
            engine.Deactivate(processId);
        }
    }

    /// <summary>Stops pending timers and restores every switched monitor.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            foreach (var pendingStop in pendingStops.Values)
                pendingStop.Timer.Dispose();

            pendingStops.Clear();
            trackedProcesses.Clear();
            engine.CloseAll();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Process {ProcessId} exited")]
    private static partial void LogProcessExited(ILogger logger, uint processId);

    private readonly record struct PendingStop(long Sequence, ITimer Timer);
}
