using System.Runtime.InteropServices;
using DoviSwitch.Composition;
using DoviSwitch.Platform.Display;
using DoviSwitch.Storage;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace DoviSwitch;

[ExcludeFromCodeCoverage(Justification = "Process boundary: binds the real console, user32 and Ctrl+C to the composition root.")]
internal static class Program
{
    /// <summary>Runs DoviSwitch on the real machine and console.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <returns>Process exit code.</returns>
    public static int Main(string[] args)
    {
        using var stopping = CancelOnCtrlC();
        return AppComposition.Run(args, CurrentProcessEnvironment(), stopping.Token);
    }

    private static CancellationTokenSource CancelOnCtrlC()
    {
        var stopping = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            stopping.Cancel();
        };
        return stopping;
    }

    private static AppEnvironment CurrentProcessEnvironment()
    {
        return new AppEnvironment(
            AppPaths.Default,
            new User32DisplayConfig(),
            Environment.ProcessPath ?? throw new InvalidOperationException("Cannot locate the DoviSwitch executable."),
            Console.Out,
            Console.Error);
    }
}
