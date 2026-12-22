using System.Diagnostics;
using DoviSwitch.Platform;

namespace DoviSwitch.Tests.Platform;

internal sealed class ProcessExitMonitorTests
{
    private const uint SystemProcessId = 4;

    private static readonly string CommandPrompt = Path.Combine(Environment.SystemDirectory, "cmd.exe");

    [Test]
    public async Task Calls_back_once_the_watched_process_exits()
    {
        using var child = StartCommandPrompt();
        var exited = new TaskCompletionSource();
        var watching = new ProcessExitMonitor().TryWatch((uint)child.Id, exited.SetResult);

        await child.StandardInput.WriteLineAsync("exit");

        await Assert.That(watching).IsTrue();
        await exited.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Test]
    public async Task Refuses_a_resolved_process_that_exited_and_released_its_id()
    {
        var child = StartCommandPrompt();
        var resolved = Process.GetProcessById(child.Id);
        child.Kill();
        await child.WaitForExitAsync();
        child.Dispose();

        var watching = ProcessExitMonitor.TryWatch(resolved, () => { });

        await Assert.That(watching).IsFalse();
    }

    private static Process StartCommandPrompt()
    {
        var child = new Process { StartInfo = new ProcessStartInfo(CommandPrompt) { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true } };
        child.Start();
        return child;
    }

    [Test]
    [Arguments(uint.MaxValue)]
    [Arguments(SystemProcessId)]
    public async Task Refuses_a_process_that_is_not_running_or_not_accessible(uint processId)
    {
        var watching = new ProcessExitMonitor().TryWatch(processId, () => { });

        await Assert.That(watching).IsFalse();
    }
}
