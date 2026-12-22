using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DoviSwitch.Platform.Display;
using Windows.Win32.Devices.Display;

namespace DoviSwitch.Tests.Support;

/// <summary>Answers DisplayConfig packets like Windows does, for a fixed set of connected targets.</summary>
internal sealed class FakeDisplayConfigApi(params FakeDisplayConfigApi.Target[] targets) : IDisplayConfigApi
{
    private const int ErrorInvalidParameter = 87;

    // The private flavor requests carry their flavor right after the standard header.
    private static readonly int FlavorOffset = Unsafe.SizeOf<DISPLAYCONFIG_DEVICE_INFO_HEADER>();

    /// <summary>Gets the header (type, size, target) of every packet received, in order.</summary>
    public List<(DISPLAYCONFIG_DEVICE_INFO_TYPE Type, uint Size, DisplayTarget Target)> Packets { get; } = [];

    /// <summary>Gets or sets the error returned by every set request.</summary>
    public int SetResult { get; set; }

    public IReadOnlyList<DisplayTarget> GetActiveTargets()
    {
        return [.. targets.Select(target => target.Id)];
    }

    public int GetDeviceInfo(Span<byte> packet)
    {
        var target = Receive(packet);
        return Packets[^1].Type == DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME
            ? WriteNames(packet, target)
            : WriteFlavor(packet, target);
    }

    private static int WriteNames(Span<byte> packet, Target target)
    {
        if (target.DevicePath is null)
            return ErrorInvalidParameter;

        ref var names = ref MemoryMarshal.AsRef<DISPLAYCONFIG_TARGET_DEVICE_NAME>(packet);
        target.FriendlyName.CopyTo(names.monitorFriendlyDeviceName.AsSpan());
        target.DevicePath.CopyTo(names.monitorDevicePath.AsSpan());
        return 0;
    }

    private static int WriteFlavor(Span<byte> packet, Target target)
    {
        if (target.Flavor is not { } flavor)
            return ErrorInvalidParameter;

        BinaryPrimitives.WriteUInt32LittleEndian(packet[FlavorOffset..], flavor);
        return 0;
    }

    public int SetDeviceInfo(Span<byte> packet)
    {
        var target = Receive(packet);
        if (SetResult == 0)
            target.Flavor = BinaryPrimitives.ReadUInt32LittleEndian(packet[FlavorOffset..]);

        return SetResult;
    }

    private Target Receive(ReadOnlySpan<byte> packet)
    {
        var header = MemoryMarshal.Read<DISPLAYCONFIG_DEVICE_INFO_HEADER>(packet);
        var id = new DisplayTarget(header.adapterId, header.id);
        Packets.Add((header.type, header.size, id));
        return targets.Single(target => target.Id == id);
    }

    /// <summary>A connected target; a null path or flavor makes the matching request fail.</summary>
    internal sealed class Target(DisplayTarget id, string? devicePath, string friendlyName, uint? flavor)
    {
        public DisplayTarget Id { get; } = id;

        public string? DevicePath { get; } = devicePath;

        public string FriendlyName { get; } = friendlyName;

        public uint? Flavor { get; set; } = flavor;
    }
}
