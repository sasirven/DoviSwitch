using DoviSwitch.Platform.Etw;

namespace DoviSwitch.Tests.Platform.Etw;

internal sealed class EtwAccessProbeTests
{
    [Test]
    public async Task Succeeds_when_a_session_can_start()
    {
        await Assert.That(new EtwAccessProbe(EtwSessionNames.Unique()).CanStartSession()).IsTrue();
    }

    [Test]
    public async Task Fails_when_windows_refuses_the_session()
    {
        await Assert.That(new EtwAccessProbe(EtwSessionNames.TooLong).CanStartSession()).IsFalse();
    }
}
