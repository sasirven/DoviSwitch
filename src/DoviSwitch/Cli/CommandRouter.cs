using Microsoft.Extensions.Logging;

namespace DoviSwitch.Cli;

/// <summary>Finds the command that handles the arguments, prints help otherwise, and reports expected failures.</summary>
internal sealed partial class CommandRouter(
    IReadOnlyList<ICommand> commands,
    TextWriter output,
    TextWriter error,
    ILogger<CommandRouter> logger)
{
    private const string Header = "DoviSwitch - switches Windows' Dolby Vision mode around video playback.";

    /// <summary>Executes the command matching <paramref name="args" />.</summary>
    /// <param name="args">Command-line arguments without global flags.</param>
    /// <returns>Process exit code: the command's, 0 for help, 2 for unknown arguments, 1 for a reported failure.</returns>
    public int Run(IReadOnlyList<string> args)
    {
        try
        {
            return ExecuteMatchingCommand(args);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException or IOException)
        {
            LogFailed(logger, ex.Message);
            error.WriteLine(ex.Message);
            return 1;
        }
    }

    private int ExecuteMatchingCommand(IReadOnlyList<string> args)
    {
        var command = commands.FirstOrDefault(candidate => candidate.CanHandle(args));
        if (command is not null)
            return command.Execute(args);

        output.WriteLine(BuildUsage());
        return args.Count == 0 ? 0 : 2;
    }

    private string BuildUsage()
    {
        var syntaxWidth = commands.Max(command => command.Syntax.Length);
        var lines = commands.Select(command => $"  doviswitch {command.Syntax.PadRight(syntaxWidth)}  {command.Description}");
        return string.Join(Environment.NewLine, [Header, "", .. lines]);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);
}
