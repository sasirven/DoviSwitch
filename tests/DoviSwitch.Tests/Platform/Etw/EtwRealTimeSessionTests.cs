using DoviSwitch.Platform.Etw;

namespace DoviSwitch.Tests.Platform.Etw;

/// <summary>Real ETW round trips with plugin-shaped string events; requires 'Performance Log Users' membership.</summary>
internal sealed class EtwRealTimeSessionTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly PluginTraceProvider plugin = new();
    private readonly CancellationTokenSource stopping = new();

    public void Dispose()
    {
        stopping.Dispose();
        plugin.Dispose();
    }

    [Test]
    public async Task Delivers_the_provider_messages_with_their_process_id()
    {
        var received = new TaskCompletionSource<(uint ProcessId, string Message)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = StartSession((processId, message) => received.TrySetResult((processId, message.ToString())));

        await plugin.WriteUntilAsync(() => received.Task.IsCompleted || running.IsCompleted, TraceLines.StreamStart);
        await stopping.CancelAsync();
        await running.WaitAsync(Timeout, CancellationToken.None);

        await Assert.That(await received.Task).IsEqualTo(((uint)Environment.ProcessId, TraceLines.StreamStart));
    }

    [Test]
    public async Task Rethrows_a_handler_failure_after_closing_the_session()
    {
        var running = StartSession((_, _) => throw new InvalidOperationException("handler failed"));

        await plugin.WriteUntilAsync(() => running.IsCompleted, TraceLines.StreamStart);

        await Assert.That(() => running.WaitAsync(Timeout, CancellationToken.None)).Throws<InvalidOperationException>().WithMessage("handler failed", StringComparison.Ordinal);
    }

    [Test]
    public async Task Returns_at_once_when_already_cancelled()
    {
        await stopping.CancelAsync();

        await StartSession((_, _) => { }).WaitAsync(Timeout, CancellationToken.None);
    }

    private Task StartSession(TraceMessageHandler onMessage)
    {
        var session = new EtwRealTimeSession(EtwSessionNames.Unique(), plugin.Provider);
        return Task.Run(() => session.Run(onMessage, stopping.Token), CancellationToken.None);
    }
}
