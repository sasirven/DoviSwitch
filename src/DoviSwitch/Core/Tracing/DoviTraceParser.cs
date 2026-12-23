namespace DoviSwitch.Core.Tracing;

/// <summary>Parses raw trace messages emitted by <c>DolbyVisionPlugin.dll</c>.</summary>
internal static class DoviTraceParser
{
    private const string DeviceIdPrefix = "DeviceId= [";
    private const string DisplayPathPrefix = "CURRENT_DISPLAY_PATH_GUID, value = ";

    private static readonly (string Marker, DoviEventKind Kind)[] StreamMarkers =
    [
        ("CRendererEffect::InitDoviComponents: InitDoviComponents", DoviEventKind.StreamActive),
        ("CRendererEffect::SetOutputType: API End SetOutputType", DoviEventKind.StreamActive),
        ("CRendererEffect::ProcessInput:", DoviEventKind.StreamActive),
        ("CRendererEffect::ProcessMessage: MFT_MESSAGE_NOTIFY_END_STREAMING", DoviEventKind.StreamEnding),
    ];

    /// <summary>Recognizes the monitor and stream lifecycle messages.</summary>
    /// <param name="message">One trace message, as emitted by the plugin.</param>
    /// <returns>The Dolby Vision event, or <see langword="null" /> for any other message.</returns>
    public static DoviTraceEvent? Parse(ReadOnlySpan<char> message)
    {
        var monitorKey = ReadMonitorKey(message);
        return monitorKey.Length > 0
            ? new DoviTraceEvent(DoviEventKind.MonitorChanged, monitorKey)
            : ClassifyStreamMessage(message);
    }

    private static string ReadMonitorKey(ReadOnlySpan<char> message)
    {
        var deviceId = ReadBracketedDeviceId(message);
        return deviceId.IsEmpty ? ReadDisplayPathGuid(message).ToString() : deviceId.ToString();
    }

    private static ReadOnlySpan<char> ReadBracketedDeviceId(ReadOnlySpan<char> message)
    {
        var value = ReadValueAfter(message, DeviceIdPrefix);
        var closingBracket = value.IndexOf(']');
        return closingBracket < 0 ? [] : value[..closingBracket].Trim();
    }

    private static ReadOnlySpan<char> ReadDisplayPathGuid(ReadOnlySpan<char> message)
    {
        var value = ReadValueAfter(message, DisplayPathPrefix);
        var comma = value.IndexOf(',');
        return (comma < 0 ? value : value[..comma]).Trim();
    }

    private static ReadOnlySpan<char> ReadValueAfter(ReadOnlySpan<char> message, string prefix)
    {
        var prefixStart = message.IndexOf(prefix, StringComparison.Ordinal);
        return prefixStart < 0 ? [] : message[(prefixStart + prefix.Length)..];
    }

    private static DoviTraceEvent? ClassifyStreamMessage(ReadOnlySpan<char> message)
    {
        foreach (var (marker, kind) in StreamMarkers)
        {
            if (message.Contains(marker, StringComparison.Ordinal))
                return new DoviTraceEvent(kind);
        }

        return null;
    }
}
