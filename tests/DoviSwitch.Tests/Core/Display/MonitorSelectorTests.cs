namespace DoviSwitch.Tests.Core.Display;

internal sealed class MonitorSelectorTests
{
    private static readonly MonitorInfo[] Monitors =
    [
        new("a", "ROG PG32UCDM", HdrFlavor.Hdr10),
        new("b", "LG OLED TV", HdrFlavor.DolbyVision),
        new("c", "Office SDR", Flavor: null),
    ];

    [Test]
    [Arguments(new string[0], new[] { "a", "b" })]
    [Arguments(new[] { "pg32" }, new[] { "a" })]
    [Arguments(new[] { "oled", "nothing" }, new[] { "b" })]
    [Arguments(new[] { "office" }, new string[0])]
    public async Task Selects_capable_monitors_matching_any_pattern(string[] patterns, string[] expectedKeys)
    {
        var selected = MonitorSelector.Select(Monitors, patterns);

        await Assert.That(selected.Select(monitor => monitor.Key)).IsEquivalentTo(expectedKeys);
    }
}
