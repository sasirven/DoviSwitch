using DoviSwitch.Core.Watching;


namespace DoviSwitch.Cli.Commands;

internal sealed class AutostartCommand(IAutostart autostart, TextWriter output) : ICommand
{
    public string Syntax => "watch install|uninstall";

    public string Description => "start the watcher at logon (per user, no admin)";

    /// <inheritdoc />
    public bool CanHandle(IReadOnlyList<string> args)
    {
        return args is ["watch", "install" or "uninstall"];
    }

    /// <inheritdoc />
    public int Execute(IReadOnlyList<string> args)
    {
        if (args[1] is "install")
        {
            autostart.Enable();
            output.WriteLine("Watcher will start at logon (or run 'doviswitch watch' now).");
        }
        else
        {
            autostart.Disable();
            output.WriteLine("Watcher autostart removed.");
        }

        return 0;
    }
}
