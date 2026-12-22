using DoviSwitch.Cli;
using DoviSwitch.Cli.Commands;
using DoviSwitch.Core.Watching;
using DoviSwitch.Logging;
using DoviSwitch.Platform;
using DoviSwitch.Platform.Display;
using DoviSwitch.Platform.Etw;
using DoviSwitch.Storage;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Composition;

/// <summary>
///     The only place that knows every concrete type: builds the object graph by hand (no DI container, keeping Native
///     AOT small and trim-safe).
/// </summary>
internal static class AppComposition
{
    private const string VerboseFlag = "--verbose";

    /// <summary>Builds the application for <paramref name="environment" /> and runs the command in <paramref name="args" />.</summary>
    /// <param name="args">Command-line arguments, including the global <c>--verbose</c> flag.</param>
    /// <param name="environment">What the application takes from the machine and the process.</param>
    /// <param name="stopping">Stops the watcher (Ctrl+C in the real process).</param>
    /// <returns>Process exit code.</returns>
    public static int Run(string[] args, AppEnvironment environment, CancellationToken stopping)
    {
        var verbose = args.Contains(VerboseFlag, StringComparer.Ordinal);
        using var loggerFactory = LoggerFactory.Create(builder => builder
            .SetMinimumLevel(LogLevel.Information)
            .AddProvider(new FileLoggerProvider(environment.Paths.LogFile, verbose ? environment.Out : null)));
        return CreateRouter(environment, loggerFactory, stopping)
            .Run([.. args.Where(arg => !string.Equals(arg, VerboseFlag, StringComparison.Ordinal))]);
    }

    private static CommandRouter CreateRouter(AppEnvironment environment, ILoggerFactory loggerFactory, CancellationToken stopping)
    {
        var configStore = new RegistryConfigStore(environment.ConfigKeyPath);
        var display = new WindowsDisplay(environment.DisplayConfig);
        var autostart = new RegistryAutostart(environment.ExecutablePath, environment.AutostartRunKeyPath);
        var output = environment.Out;
        ICommand[] commands =
        [
            new WatchCommand(
                configStore,
                display,
                CreateWatcher(environment, loggerFactory),
                environment.Error,
                environment.SingleInstanceName,
                stopping),
            new AutostartCommand(autostart, output),
            new DvCommand(configStore, display, output),
            new DoctorCommand(
                display,
                new EtwAccessProbe(environment.ProbeSessionName),
                autostart,
                configStore,
                environment.Paths.LogFile,
                environment.SingleInstanceName,
                output),
            new ConfigCommand(configStore, output),
        ];
        return new CommandRouter(commands, output, environment.Error, loggerFactory.CreateLogger<CommandRouter>());
    }

    private static Watcher CreateWatcher(AppEnvironment environment, ILoggerFactory loggerFactory)
    {
        return new Watcher(
            new EtwRealTimeSession(environment.TraceSessionName, environment.TraceProvider),
            new ProcessExitMonitor(),
            TimeProvider.System,
            loggerFactory);
    }
}
