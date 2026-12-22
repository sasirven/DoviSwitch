namespace DoviSwitch.Tests.Support;

/// <summary>Stateful display: remembers the flavor of each monitor, every switch request and every monitor listing.</summary>
internal sealed class FakeDisplay(params MonitorInfo[] monitors) : IDisplay
{
    private readonly Dictionary<string, HdrFlavor?> flavors =
        monitors.ToDictionary(monitor => monitor.Key, monitor => monitor.Flavor, StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> unplugged = [with(StringComparer.OrdinalIgnoreCase)];

    public List<(string Key, HdrFlavor Flavor)> Requests { get; } = [];

    /// <summary>Gets how many times the monitors were listed; in Windows each listing queries every display target.</summary>
    public int MonitorQueries { get; private set; }

    /// <summary>Gets or sets the exception thrown by every switch request.</summary>
    public Exception? FailWith { get; set; }

    /// <summary>Gets or sets a value indicating whether switch requests are accepted but have no effect.</summary>
    public bool IgnoreRequests { get; set; }

    public HdrFlavor? FlavorOf(string key)
    {
        return flavors[key];
    }

    /// <summary>Turns HDR off on a monitor: it no longer reports a flavor.</summary>
    public void TurnOffHdr(string key)
    {
        flavors[key] = null;
    }

    /// <summary>Disconnects a monitor: <see cref="GetMonitors" /> no longer lists it.</summary>
    public void Unplug(string key)
    {
        unplugged.Add(key);
    }

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        MonitorQueries++;
        return
        [
            .. monitors
                .Where(monitor => !unplugged.Contains(monitor.Key))
                .Select(monitor => monitor with { Flavor = flavors[monitor.Key] }),
        ];
    }

    public HdrFlavor? GetFlavor(MonitorInfo monitor)
    {
        return flavors[monitor.Key];
    }

    public void SetFlavor(MonitorInfo monitor, HdrFlavor flavor)
    {
        if (FailWith is not null)
            throw FailWith;

        Requests.Add((monitor.Key, flavor));
        if (!IgnoreRequests)
            flavors[monitor.Key] = flavor;
    }
}
