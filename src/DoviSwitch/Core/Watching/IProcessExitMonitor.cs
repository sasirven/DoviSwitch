namespace DoviSwitch.Core.Watching;

/// <summary>Notifies when a playback process exits, so its monitors are restored at once.</summary>
internal interface IProcessExitMonitor
{
    /// <summary>Calls <paramref name="onExited" /> once when the process exits.</summary>
    /// <param name="processId">Process to watch.</param>
    /// <param name="onExited">Callback raised on a thread-pool thread.</param>
    /// <returns><see langword="false" /> when the process is not running or cannot be watched.</returns>
    bool TryWatch(uint processId, Action onExited);
}
