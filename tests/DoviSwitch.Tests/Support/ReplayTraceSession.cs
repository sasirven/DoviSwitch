namespace DoviSwitch.Tests.Support;

/// <summary>Delivers a fixed list of trace messages, then returns as if cancelled.</summary>
internal sealed class ReplayTraceSession(params (uint ProcessId, string Message)[] messages) : ITraceSession
{
    public CancellationToken ReceivedToken { get; private set; }

    public void Run(TraceMessageHandler onMessage, CancellationToken cancellationToken)
    {
        ReceivedToken = cancellationToken;
        foreach (var (processId, message) in messages)
            onMessage(processId, message);
    }
}
