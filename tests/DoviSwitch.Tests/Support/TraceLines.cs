namespace DoviSwitch.Tests.Support;

/// <summary>Real <c>DolbyVisionPlugin.dll</c> trace messages captured during playback.</summary>
internal static class TraceLines
{
    public const string StreamStart = "[RendererEffect.cpp:323] CRendererEffect::InitDoviComponents: InitDoviComponents";
    public const string OutputTypeSet = "[RendererEffect.cpp:1081] CRendererEffect::SetOutputType: API End SetOutputType";
    public const string StreamEnd = "[RendererEffect.cpp:1276] CRendererEffect::ProcessMessage: MFT_MESSAGE_NOTIFY_END_STREAMING";
    public const string Unrelated = "[RendererEffect.cpp:1232] CRendererEffect::ProcessMessage: MFT_MESSAGE_SET_D3D_MANAGER";

    public static string MonitorChanged(string monitorKey)
    {
        return $"[SettingsHelper.cpp:118] GetDisplayMonitorInfo: ---DisplayMonitor--- DeviceId= [{monitorKey}], PanelId = [X]";
    }
}
