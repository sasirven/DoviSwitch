using System.ComponentModel;
using System.Runtime.InteropServices;
using DoviSwitch.Platform.Etw;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace DoviSwitch.Tests.Support;

/// <summary>
///     Writes plain UTF-16 trace strings with <c>EventWriteString</c>, exactly like <c>DolbyVisionPlugin.dll</c>, under
///     a unique provider id so an installed watcher never sees them.
/// </summary>
internal sealed partial class PluginTraceProvider : IDisposable
{
    private const byte Level = 4;
    private const ulong Keywords = 1;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan WriteInterval = TimeSpan.FromMilliseconds(50);

    private readonly long registration;

    public PluginTraceProvider()
    {
        var error = EventRegister(Provider.Id, enableCallback: 0, callbackContext: 0, out registration);
        if (error != 0)
            throw new Win32Exception((int)error);
    }

    public EtwProvider Provider { get; } = new(Guid.NewGuid(), Level, Keywords);

    public void Dispose()
    {
        _ = EventUnregister(registration);
    }

    /// <summary>
    ///     Repeats <paramref name="messages" /> until <paramref name="done" /> holds: a real-time session only receives
    ///     events written after it enabled the provider.
    /// </summary>
    public async Task WriteUntilAsync(Func<bool> done, params string[] messages)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!done())
        {
            foreach (var message in messages)
                _ = EventWriteString(registration, Level, Keywords, message);

            await Task.Delay(WriteInterval, timeout.Token);
        }
    }

    [LibraryImport("advapi32.dll")]
    private static partial uint EventRegister(in Guid providerId, nint enableCallback, nint callbackContext, out long registrationHandle);

    [LibraryImport("advapi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint EventWriteString(long registrationHandle, byte level, ulong keyword, string text);

    [LibraryImport("advapi32.dll")]
    private static partial uint EventUnregister(long registrationHandle);
}
