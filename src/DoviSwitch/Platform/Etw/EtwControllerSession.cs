using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.Diagnostics.Etw;

namespace DoviSwitch.Platform.Etw;

/// <summary>A named real-time ETW session, stopped on dispose.</summary>
internal sealed class EtwControllerSession : IDisposable
{
    // Wnode.ClientContext 1: timestamps from the high-resolution performance counter.
    private const uint QueryPerformanceCounterClock = 1;

    // The plugin logs about one event every 2 s, so small buffers are enough.
    private const uint BufferSizeKilobytes = 4;

    // Deliver a lone event within a second instead of holding it until a buffer fills.
    private const uint FlushTimerSeconds = 1;

    private readonly ulong sessionHandle;
    private readonly string sessionName;

    private EtwControllerSession(ulong sessionHandle, string sessionName)
    {
        this.sessionHandle = sessionHandle;
        this.sessionName = sessionName;
    }

    /// <summary>Starts the session, replacing one left behind by a crashed run.</summary>
    /// <param name="sessionName">Name of the ETW session, unique on the machine.</param>
    /// <returns>The started session; dispose it to stop the session.</returns>
    /// <exception cref="InvalidOperationException">Windows refused to start the session.</exception>
    public static EtwControllerSession Start(string sessionName)
    {
        Stop(sessionHandle: 0, sessionName);
        var properties = RealTimeProperties();
        EtwResult.ThrowIfFailed(
            (uint)PInvoke.StartTrace(out var sessionHandle, sessionName, ref properties.Properties),
            $"start the ETW session '{sessionName}'");
        return new EtwControllerSession(sessionHandle, sessionName);
    }

    /// <summary>Makes <paramref name="provider" /> deliver its events to this session.</summary>
    /// <param name="provider">Provider, level and keywords to enable.</param>
    /// <exception cref="InvalidOperationException">Windows refused to enable the provider.</exception>
    public void EnableProvider(EtwProvider provider)
    {
        EtwResult.ThrowIfFailed(
            (uint)PInvoke.EnableTraceEx2(
                sessionHandle,
                provider.Id,
                (uint)ENABLECALLBACK_ENABLED_STATE.EVENT_CONTROL_CODE_ENABLE_PROVIDER,
                provider.Level,
                provider.Keywords,
                MatchAllKeyword: 0,
                Timeout: 0,
                EnableParameters: null),
            $"enable the ETW provider {provider.Id}");
    }

    /// <summary>Stops the session.</summary>
    public void Dispose()
    {
        Stop(sessionHandle, sessionName);
    }

    private static void Stop(ulong sessionHandle, string sessionName)
    {
        var properties = RealTimeProperties();
        // Stopping a session that does not exist is expected and harmless.
        _ = PInvoke.ControlTrace(sessionHandle, sessionName, ref properties.Properties, EVENT_TRACE_CONTROL.EVENT_TRACE_CONTROL_STOP);
    }

    private static SessionProperties RealTimeProperties()
    {
        SessionProperties session = default;
        ref var properties = ref session.Properties;
        properties.Wnode.BufferSize = (uint)Unsafe.SizeOf<SessionProperties>();
        properties.Wnode.ClientContext = QueryPerformanceCounterClock;
        properties.Wnode.Flags = PInvoke.WNODE_FLAG_TRACED_GUID;
        properties.BufferSize = BufferSizeKilobytes;
        // A single buffer keeps events from different CPUs in order: the stop debounce relies on that order.
        properties.LogFileMode = PInvoke.EVENT_TRACE_REAL_TIME_MODE | PInvoke.EVENT_TRACE_NO_PER_PROCESSOR_BUFFERING;
        properties.FlushTimer = FlushTimerSeconds;
        properties.LoggerNameOffset = (uint)Unsafe.SizeOf<EVENT_TRACE_PROPERTIES>();
        return session;
    }

    /// <summary><c>EVENT_TRACE_PROPERTIES</c> followed by the buffer Windows copies the session name into.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct SessionProperties
    {
        public EVENT_TRACE_PROPERTIES Properties;
        public SessionNameBuffer SessionName;
    }

    /// <summary>Room for a session name of up to 67 characters and its terminating null.</summary>
    [InlineArray(68)]
    private struct SessionNameBuffer
    {
        [SuppressMessage("Major Code Smell", "S1144:Unused private types or members should be removed", Justification = "Storage of the inline array.")]
        [SuppressMessage("Roslynator", "RCS1169:Make field read-only", Justification = "Windows writes the session name here.")]
        [SuppressMessage("Roslynator", "RCS1213:Remove unused member declaration", Justification = "Storage of the inline array.")]
        private char first;
    }
}
