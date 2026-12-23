using DoviSwitch.Core.Tracing;


namespace DoviSwitch.Platform.Etw;

/// <summary>Checks ETW access by starting and immediately stopping a throw-away session.</summary>
internal sealed class EtwAccessProbe(string probeSessionName) : ITraceAccessProbe
{
    /// <inheritdoc />
    public bool CanStartSession()
    {
        try
        {
            using var session = EtwControllerSession.Start(probeSessionName);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
