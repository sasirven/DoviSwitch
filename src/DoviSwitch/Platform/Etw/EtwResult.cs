using System.Runtime.InteropServices;
using Windows.Win32.Foundation;

namespace DoviSwitch.Platform.Etw;

internal static class EtwResult
{
    /// <summary>The handle <c>OpenTrace</c> returns on failure (<c>INVALID_PROCESSTRACE_HANDLE</c>).</summary>
    public const ulong InvalidProcessTraceHandle = ulong.MaxValue;

    /// <summary>Throws when a Win32 ETW <paramref name="status" /> is not <c>ERROR_SUCCESS</c>.</summary>
    /// <param name="status">Win32 error code returned by the ETW function.</param>
    /// <param name="action">What was attempted, completing "Could not ...".</param>
    /// <exception cref="InvalidOperationException">The status is an error.</exception>
    public static void ThrowIfFailed(uint status, string action)
    {
        if (status != 0)
            throw Failure(status, action);
    }

    /// <summary>Throws when <c>OpenTrace</c> returned an invalid handle, reporting the last Win32 error.</summary>
    /// <param name="traceHandle">Handle returned by <c>OpenTrace</c>.</param>
    /// <exception cref="InvalidOperationException">The handle is invalid.</exception>
    public static void ThrowIfInvalid(ulong traceHandle)
    {
        if (traceHandle == InvalidProcessTraceHandle)
            throw Failure((uint)Marshal.GetLastPInvokeError(), "open the ETW trace");
    }

    private static InvalidOperationException Failure(uint status, string action)
    {
        return new InvalidOperationException(status == (uint)WIN32_ERROR.ERROR_ACCESS_DENIED
            ? $"Could not {action}: access denied. Add your user to 'Performance Log Users' (S-1-5-32-559) or run elevated."
            : $"Could not {action} (error {status}).");
    }
}
