using DoviSwitch.Core.Display;
using DoviSwitch.Storage;

namespace DoviSwitch.Cli.Commands;

internal sealed class DvCommand(RegistryConfigStore configStore, IDisplay display, TextWriter output) : ICommand
{
    public string Syntax => "dv on|off";

    public string Description => "switch right now";

    /// <inheritdoc />
    public bool CanHandle(IReadOnlyList<string> args)
    {
        return args is ["dv", _];
    }

    /// <summary>Switches the configured Dolby Vision monitors on or off.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>0 when at least one monitor was switched, 1 when no monitor matched.</returns>
    /// <exception cref="ArgumentException">The state is neither <c>on</c> nor <c>off</c>.</exception>
    public int Execute(IReadOnlyList<string> args)
    {
        var flavor = ParseRequestedFlavor(args[1]);
        var monitors = MonitorSelector.Select(display.GetMonitors(), configStore.Load().Monitors);
        foreach (var monitor in monitors)
        {
            display.SetFlavor(monitor, flavor);
            output.WriteLine($"{monitor.Name}: {display.GetFlavor(monitor)}");
        }

        return monitors.Count > 0 ? 0 : 1;
    }

    private static HdrFlavor ParseRequestedFlavor(string state)
    {
        return state switch
        {
            "on" => HdrFlavor.DolbyVision,
            "off" => HdrFlavor.Hdr10,
            _ => throw new ArgumentException("Use 'dv on' or 'dv off'.", nameof(state)),
        };
    }
}
