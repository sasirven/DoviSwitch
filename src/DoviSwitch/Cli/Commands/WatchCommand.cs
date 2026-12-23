using DoviSwitch.Core.Display;
using DoviSwitch.Core.Watching;
using DoviSwitch.Storage;

namespace DoviSwitch.Cli.Commands;

/// <summary>Runs the single-instance watcher in the foreground (autostart launches it headless).</summary>
internal sealed class WatchCommand(
    RegistryConfigStore configStore,
    IDisplay display,
    Watcher watcher,
    TextWriter error,
    string singleInstanceName,
    CancellationToken stopping) : ICommand
{
    public string Syntax => "watch";

    public string Description => "detect Dolby Vision playback and switch automatically (background)";

    /// <inheritdoc />
    public bool CanHandle(IReadOnlyList<string> args)
    {
        return args is ["watch"];
    }

    /// <summary>Blocks until stopped, unless another watcher already runs.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>0 once stopped, 1 when another watcher is already running.</returns>
    public int Execute(IReadOnlyList<string> args)
    {
        using var singleInstance = new Mutex(initiallyOwned: true, singleInstanceName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            error.WriteLine("The watcher is already running.");
            return 1;
        }

        watcher.Run(configStore.Load(), display, stopping);
        return 0;
    }
}
