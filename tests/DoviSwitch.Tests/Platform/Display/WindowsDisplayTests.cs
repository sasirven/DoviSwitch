using DoviSwitch.Platform.Display;
using Windows.Win32.Devices.Display;
using Target = DoviSwitch.Tests.Support.FakeDisplayConfigApi.Target;

namespace DoviSwitch.Tests.Platform.Display;

internal sealed class WindowsDisplayTests
{
    private const string MonitorPath = @"\\?\DISPLAY#AUS32A1#5&1&UID4353";

    private static readonly DisplayTarget MonitorTarget = new(AdapterId: 0x1_0000_0002, TargetId: 4353);

    private readonly FakeDisplayConfigApi api = new(
        new Target(new DisplayTarget(1, 1), devicePath: null, "Mirror", flavor: 1),
        new Target(MonitorTarget, MonitorPath, "PG32UCDM", flavor: 1),
        new Target(new DisplayTarget(1, 3), @"\\?\DISPLAY#SDR", "Office", flavor: null),
        new Target(new DisplayTarget(1, 4), @"\\?\DISPLAY#NEW", "Future", flavor: 7));

    private readonly MonitorInfo monitor = new(MonitorPath.ToLowerInvariant(), "PG32UCDM", HdrFlavor.Hdr10);

    [Test]
    public async Task GetMonitors_lists_named_targets_with_their_known_flavor()
    {
        var monitors = new WindowsDisplay(api).GetMonitors();

        await Assert.That(monitors).IsEquivalentTo(
        [
            new MonitorInfo(MonitorPath, "PG32UCDM", HdrFlavor.Hdr10),
            new MonitorInfo(@"\\?\DISPLAY#SDR", "Office", Flavor: null),
            new MonitorInfo(@"\\?\DISPLAY#NEW", "Future", Flavor: null),
        ]);
    }

    [Test]
    public async Task Requests_carry_their_type_size_and_target()
    {
        new WindowsDisplay(api).GetFlavor(monitor);

        await Assert.That(api.Packets).Contains((DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME, 420u, MonitorTarget));
        await Assert.That(api.Packets[^1]).IsEqualTo((WindowsDisplay.GetFlavorRequest, 28u, MonitorTarget));
    }

    [Test]
    public async Task GetFlavor_of_a_disconnected_monitor_is_null()
    {
        var flavor = new WindowsDisplay(api).GetFlavor(monitor with { Key = "unplugged" });

        await Assert.That(flavor).IsNull();
    }

    [Test]
    [Arguments(HdrFlavor.DolbyVision)]
    [Arguments(HdrFlavor.Hdr10)]
    public async Task SetFlavor_sends_the_flavor_to_the_monitor_target(HdrFlavor flavor)
    {
        var display = new WindowsDisplay(api);

        display.SetFlavor(monitor, flavor);

        await Assert.That(api.Packets[^1]).IsEqualTo((WindowsDisplay.SetFlavorRequest, 24u, MonitorTarget));
        await Assert.That(display.GetFlavor(monitor)).IsEqualTo(flavor);
    }

    [Test]
    public async Task SetFlavor_reports_a_rejected_request()
    {
        api.SetResult = 31;

        await Assert.That(() => new WindowsDisplay(api).SetFlavor(monitor, HdrFlavor.DolbyVision))
            .Throws<InvalidOperationException>()
            .WithMessage("Windows rejected the Dolby Vision request (error 31).", StringComparison.Ordinal);
    }

    [Test]
    public async Task SetFlavor_reports_a_disconnected_monitor()
    {
        await Assert.That(() => new WindowsDisplay(api).SetFlavor(monitor with { Key = "unplugged" }, HdrFlavor.DolbyVision))
            .Throws<InvalidOperationException>()
            .WithMessage("Monitor 'PG32UCDM' is no longer connected.", StringComparison.Ordinal);
    }
}
