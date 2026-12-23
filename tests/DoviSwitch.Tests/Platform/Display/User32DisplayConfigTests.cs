using System.Runtime.InteropServices;
using DoviSwitch.Platform.Display;
using Windows.Win32.Devices.Display;

namespace DoviSwitch.Tests.Platform.Display;

/// <summary>Smoke tests against the real user32 API; they hold on any machine, with or without monitors.</summary>
internal sealed class User32DisplayConfigTests
{
    private const uint UnknownTargetId = 0xFFFF;

    private readonly User32DisplayConfig displayConfig = new();

    [Test]
    public async Task Every_active_monitor_reports_its_device_path()
    {
        var monitors = new WindowsDisplay(displayConfig).GetMonitors();

        var malformedKeys = monitors
            .Select(monitor => monitor.Key)
            .Where(key => !key.StartsWith(@"\\?\DISPLAY#", StringComparison.OrdinalIgnoreCase));

        await Assert.That(malformedKeys).IsEmpty();
    }

    [Test]
    public async Task Flavor_requests_for_an_unknown_target_fail_with_a_win32_error()
    {
        var getResult = displayConfig.GetDeviceInfo(
            CreatePacketForUnknownTarget(WindowsDisplay.GetFlavorRequest, size: 28));
        var setResult = displayConfig.SetDeviceInfo(
            CreatePacketForUnknownTarget(WindowsDisplay.SetFlavorRequest, size: 24));

        await Assert.That(getResult).IsNotEqualTo(0);
        await Assert.That(setResult).IsNotEqualTo(0);
    }

    private static byte[] CreatePacketForUnknownTarget(DISPLAYCONFIG_DEVICE_INFO_TYPE type, int size)
    {
        var packet = new byte[size];
        MemoryMarshal.Write(packet, new DISPLAYCONFIG_DEVICE_INFO_HEADER { type = type, size = (uint)size, id = UnknownTargetId });
        return packet;
    }
}
