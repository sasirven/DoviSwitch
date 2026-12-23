using DoviSwitch.Storage;

namespace DoviSwitch.Cli.Commands;

/// <summary>Sets the monitors DoviSwitch switches, the only setting.</summary>
internal sealed class ConfigCommand(RegistryConfigStore configStore, TextWriter output) : ICommand
{
    public string Syntax => "config set monitors [a,b]";

    public string Description => "switch only these monitors (name parts; none = every Dolby Vision monitor)";

    /// <inheritdoc />
    public bool CanHandle(IReadOnlyList<string> args)
    {
        // Windows PowerShell drops an empty "" argument, so a missing value also means "every monitor".
        return args is ["config", "set", "monitors"] or ["config", "set", "monitors", _];
    }

    /// <summary>Saves the monitor name parts; the watcher applies them when it starts.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Always 0.</returns>
    public int Execute(IReadOnlyList<string> args)
    {
        var monitors = args.Count > 3 ? SplitMonitorList(args[3]) : [];
        configStore.Save(configStore.Load() with { Monitors = monitors });
        output.WriteLine(
            $"monitors = {(monitors.Length > 0 ? string.Join(", ", monitors) : "every Dolby Vision monitor")} (applies when the watcher starts)");
        return 0;
    }

    private static string[] SplitMonitorList(string value)
    {
        return value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
