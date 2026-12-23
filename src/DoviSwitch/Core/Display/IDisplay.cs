namespace DoviSwitch.Core.Display;

/// <summary>Reads and switches the HDR flavor of the connected monitors.</summary>
internal interface IDisplay
{
    /// <summary>Lists the active monitors with their current HDR flavor.</summary>
    /// <returns>Every active monitor; <see cref="MonitorInfo.Flavor" /> is <see langword="null" /> without Dolby Vision support.</returns>
    IReadOnlyList<MonitorInfo> GetMonitors();

    /// <summary>Reads the current HDR flavor of one monitor.</summary>
    /// <param name="monitor">Monitor to query.</param>
    /// <returns>The current flavor, or <see langword="null" /> when the monitor is gone or has no Dolby Vision support.</returns>
    HdrFlavor? GetFlavor(MonitorInfo monitor);

    /// <summary>Switches the monitor to the requested HDR flavor.</summary>
    /// <param name="monitor">Target monitor to switch.</param>
    /// <param name="flavor">Desired HDR flavor.</param>
    /// <exception cref="InvalidOperationException">Windows rejected the request or the monitor disconnected.</exception>
    void SetFlavor(MonitorInfo monitor, HdrFlavor flavor);
}
