using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;

namespace DoviSwitch.Platform.Display;

/// <summary>The real <see cref="IDisplayConfigApi" />, backed by the user32 DisplayConfig functions.</summary>
[ExcludeFromCodeCoverage(Justification = "Thin user32 P/Invoke shim; results depend on the connected hardware. Packet logic is tested in WindowsDisplay.")]
internal sealed class User32DisplayConfig : IDisplayConfigApi
{
    /// <inheritdoc />
    public IReadOnlyList<DisplayTarget> GetActiveTargets()
    {
        const QUERY_DISPLAY_CONFIG_FLAGS ActivePaths = QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS;
        if (PInvoke.GetDisplayConfigBufferSizes(ActivePaths, out var pathCount, out var modeCount) != WIN32_ERROR.ERROR_SUCCESS)
            return [];

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        return PInvoke.QueryDisplayConfig(ActivePaths, ref pathCount, paths, ref modeCount, modes) != WIN32_ERROR.ERROR_SUCCESS
            ? []
            : [.. paths.Take((int)pathCount).Select(path => new DisplayTarget(ToInt64(path.targetInfo.adapterId), path.targetInfo.id))];
    }

    private static long ToInt64(LUID adapterId)
    {
        return ((long)adapterId.HighPart << 32) | adapterId.LowPart;
    }

    /// <inheritdoc />
    public int GetDeviceInfo(Span<byte> packet)
    {
        return PInvoke.DisplayConfigGetDeviceInfo(ref MemoryMarshal.AsRef<DISPLAYCONFIG_DEVICE_INFO_HEADER>(packet));
    }

    /// <inheritdoc />
    public int SetDeviceInfo(Span<byte> packet)
    {
        return PInvoke.DisplayConfigSetDeviceInfo(in MemoryMarshal.AsRef<DISPLAYCONFIG_DEVICE_INFO_HEADER>(packet));
    }
}
