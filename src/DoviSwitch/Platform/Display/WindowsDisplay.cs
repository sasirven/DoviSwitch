using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DoviSwitch.Core.Display;
using Windows.Win32.Devices.Display;

namespace DoviSwitch.Platform.Display;

/// <summary>
///     Reads and writes the "Use Dolby Vision mode" flavor through two private DisplayConfig requests
///     reverse-engineered from SystemSettings.exe (undocumented; see docs/how-it-works.md). Monitors are identified by
///     the documented target-name request.
/// </summary>
internal sealed class WindowsDisplay(IDisplayConfigApi displayConfig) : IDisplay
{
    // Not in the Windows SDK: the request types SystemSettings.exe sends to read and write the HDR flavor.
    internal const DISPLAYCONFIG_DEVICE_INFO_TYPE GetFlavorRequest = (DISPLAYCONFIG_DEVICE_INFO_TYPE)(-44);
    internal const DISPLAYCONFIG_DEVICE_INFO_TYPE SetFlavorRequest = (DISPLAYCONFIG_DEVICE_INFO_TYPE)(-43);

    /// <inheritdoc />
    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        List<MonitorInfo> monitors = [];
        foreach (var target in displayConfig.GetActiveTargets())
        {
            if (TryReadIdentity(target) is { } identity)
                monitors.Add(new MonitorInfo(identity.DevicePath, identity.FriendlyName, ReadFlavor(target)));
        }

        return monitors;
    }

    /// <inheritdoc />
    public HdrFlavor? GetFlavor(MonitorInfo monitor)
    {
        return FindTarget(monitor.Key) is { } target ? ReadFlavor(target) : null;
    }

    private HdrFlavor? ReadFlavor(DisplayTarget target)
    {
        var packet = new GetFlavorPacket { Header = CreateHeader<GetFlavorPacket>(GetFlavorRequest, target) };
        if (displayConfig.GetDeviceInfo(AsBytes(ref packet)) != 0)
            return null;

        var flavor = (HdrFlavor)packet.Flavor;
        return Enum.IsDefined(flavor) ? flavor : null;
    }

    /// <inheritdoc />
    public void SetFlavor(MonitorInfo monitor, HdrFlavor flavor)
    {
        var target = FindTarget(monitor.Key)
                     ?? throw new InvalidOperationException($"Monitor '{monitor.Name}' is no longer connected.");
        var packet = new SetFlavorPacket { Header = CreateHeader<SetFlavorPacket>(SetFlavorRequest, target), Flavor = (uint)flavor };
        var result = displayConfig.SetDeviceInfo(AsBytes(ref packet));
        if (result != 0)
            throw new InvalidOperationException($"Windows rejected the Dolby Vision request (error {result.ToString(CultureInfo.InvariantCulture)}).");
    }

    private DisplayTarget? FindTarget(string monitorKey)
    {
        return displayConfig.GetActiveTargets().FirstOrDefault(target =>
            string.Equals(TryReadIdentity(target)?.DevicePath, monitorKey, StringComparison.OrdinalIgnoreCase));
    }

    private TargetIdentity? TryReadIdentity(DisplayTarget target)
    {
        var packet = new DISPLAYCONFIG_TARGET_DEVICE_NAME
        {
            header = CreateHeader<DISPLAYCONFIG_TARGET_DEVICE_NAME>(DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME, target),
        };
        return displayConfig.GetDeviceInfo(AsBytes(ref packet)) != 0
            ? null
            : new TargetIdentity(packet.monitorDevicePath.ToString(), packet.monitorFriendlyDeviceName.ToString());
    }

    private static DISPLAYCONFIG_DEVICE_INFO_HEADER CreateHeader<TPacket>(DISPLAYCONFIG_DEVICE_INFO_TYPE requestType, DisplayTarget target)
        where TPacket : unmanaged
    {
        return new DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            type = requestType,
            size = (uint)Unsafe.SizeOf<TPacket>(),
            adapterId = target.AdapterLuid,
            id = target.TargetId,
        };
    }

    private static Span<byte> AsBytes<TPacket>(ref TPacket packet)
        where TPacket : unmanaged
    {
        return MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref packet, 1));
    }

    private readonly record struct TargetIdentity(string DevicePath, string FriendlyName);

    /// <summary>The private get-flavor request: the 28 bytes SystemSettings.exe sends; Windows fills in the flavor.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct GetFlavorPacket
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER Header;
        public uint Flavor;

        // Part of the 28 bytes SystemSettings.exe sends; DoviSwitch leaves it zero and never reads it.
        public uint Reserved;
    }

    /// <summary>The private set-flavor request: the header, then the flavor to apply (24 bytes).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct SetFlavorPacket
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER Header;
        public uint Flavor;
    }
}
