using System.ComponentModel;
using System.Diagnostics;
using DoviSwitch.Core.Watching;

namespace DoviSwitch.Platform;

/// <summary>Watches process exit through <see cref="Process.Exited" />.</summary>
internal sealed class ProcessExitMonitor : IProcessExitMonitor
{
    /// <inheritdoc />
    public bool TryWatch(uint processId, Action onExited)
    {
        var process = TryGetProcess(processId);
        return process is not null && TryWatch(process, onExited);
    }

    private static Process? TryGetProcess(uint processId)
    {
        try
        {
            return Process.GetProcessById((int)processId);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Watches an already resolved process; it may exit before the exit event is enabled.</summary>
    /// <param name="process">Process to watch; disposed once it exits or cannot be watched.</param>
    /// <param name="onExited">Callback raised on a thread-pool thread.</param>
    /// <returns><see langword="false" /> when the process already exited or cannot be accessed.</returns>
    internal static bool TryWatch(Process process, Action onExited)
    {
        process.Exited += (_, _) =>
        {
            process.Dispose();
            onExited();
        };
        return TryEnableExitEvent(process);
    }

    private static bool TryEnableExitEvent(Process process)
    {
        try
        {
            process.EnableRaisingEvents = true;
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Already gone (no longer openable) or not accessible (protected/system process).
            process.Dispose();
            return false;
        }
    }
}
