using DoviSwitch.Platform.Etw;

namespace DoviSwitch.Tests.Platform.Etw;

internal sealed class EtwControllerSessionTests : IDisposable
{
    private static readonly EtwProvider AnyProvider = new(Guid.NewGuid(), Level: 4, Keywords: 1);

    private readonly List<EtwControllerSession> startedSessions = [];

    public void Dispose()
    {
        foreach (var session in startedSessions)
            session.Dispose();
    }

    [Test]
    public async Task A_started_session_enables_a_provider()
    {
        var session = Start(EtwSessionNames.Unique());

        await Assert.That(() => session.EnableProvider(AnyProvider)).ThrowsNothing();
    }

    [Test]
    public async Task Start_replaces_a_session_left_behind_by_a_crashed_run()
    {
        var sessionName = EtwSessionNames.Unique();
        Start(sessionName);

        // Without the replacement StartTrace fails with ERROR_ALREADY_EXISTS. The stale handle is not asserted on:
        // Windows may reuse its value for the replacement.
        var replacement = Start(sessionName);

        await Assert.That(() => replacement.EnableProvider(AnyProvider)).ThrowsNothing();
    }

    [Test]
    [NotInParallel] // Windows reuses a stopped session's handle for the next session another test may start.
    public async Task A_disposed_session_cannot_enable_a_provider()
    {
        var session = Start(EtwSessionNames.Unique());

        session.Dispose();

        await Assert.That(() => session.EnableProvider(AnyProvider))
            .Throws<InvalidOperationException>()
            .WithMessageContaining($"Could not enable the ETW provider {AnyProvider.Id}", StringComparison.Ordinal);
    }

    [Test]
    public async Task Start_reports_a_session_windows_refuses()
    {
        await Assert.That(() => EtwControllerSession.Start(EtwSessionNames.TooLong))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("Could not start the ETW session", StringComparison.Ordinal);
    }

    private EtwControllerSession Start(string sessionName)
    {
        var session = EtwControllerSession.Start(sessionName);
        startedSessions.Add(session);
        return session;
    }
}
