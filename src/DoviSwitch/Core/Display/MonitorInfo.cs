namespace DoviSwitch.Core.Display;

/// <summary>A connected display monitor and its current HDR flavor.</summary>
/// <param name="Key">Stable device path that survives reboots, unlike the adapter LUID.</param>
/// <param name="Name">Human-readable monitor friendly name.</param>
/// <param name="Flavor">Current HDR flavor, or <see langword="null" /> when the monitor has no Dolby Vision capability.</param>
internal sealed record MonitorInfo(string Key, string Name, HdrFlavor? Flavor);
