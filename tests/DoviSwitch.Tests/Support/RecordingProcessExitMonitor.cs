namespace DoviSwitch.Tests.Support;

/// <summary>Accepts every process (unless told otherwise) and lets the test simulate its exit.</summary>
internal sealed class RecordingProcessExitMonitor : IProcessExitMonitor
{
    private readonly Dictionary<uint, Action> exitCallbacks = [];

    public bool AcceptsProcesses { get; set; } = true;

    public int WatchRequests { get; private set; }

    public bool TryWatch(uint processId, Action onExited)
    {
        ++WatchRequests;
        if (AcceptsProcesses)
            exitCallbacks[processId] = onExited;

        return AcceptsProcesses;
    }

    public void Exit(uint processId)
    {
        exitCallbacks[processId]();
    }
}
