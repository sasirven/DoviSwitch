namespace DoviSwitch.Tests.Support;

/// <summary>ETW session names that never collide with the installed watcher or with each other.</summary>
internal static class EtwSessionNames
{
    /// <summary>Longer than the logger name space reserved in the session properties, so Windows rejects it.</summary>
    public static readonly string TooLong = new('x', 100);

    public static string Unique()
    {
        return "DoviSwitch.Tests." + Guid.NewGuid().ToString("N");
    }
}
