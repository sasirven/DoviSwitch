namespace DoviSwitch.Core.Display;

/// <summary>Applies the <see cref="Config.AppConfig.Monitors" /> setting.</summary>
internal static class MonitorSelector
{
    /// <summary>Returns monitors reporting Dolby Vision capability, filtered by <paramref name="patterns" /> when non-empty.</summary>
    /// <param name="monitors">All detected monitors.</param>
    /// <param name="patterns">Case-insensitive monitor name fragments, or empty to include all capable monitors.</param>
    /// <returns>The capable monitors to switch, in the order of <paramref name="monitors" />.</returns>
    public static IReadOnlyList<MonitorInfo> Select(IEnumerable<MonitorInfo> monitors, IReadOnlyList<string> patterns)
    {
        var capable = monitors.Where(monitor => monitor.Flavor is not null);
        return patterns.Count == 0 ? [.. capable] : [.. capable.Where(monitor => NameMatchesAny(monitor, patterns))];
    }

    private static bool NameMatchesAny(MonitorInfo monitor, IReadOnlyList<string> patterns)
    {
        return patterns.Any(pattern => monitor.Name.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }
}
