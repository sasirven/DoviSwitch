using System.Runtime.InteropServices;
using DoviSwitch.Platform.Etw;

namespace DoviSwitch.Tests.Platform.Etw;

internal sealed class EtwResultTests
{
    private const uint ErrorInvalidHandle = 6;

    [Test]
    public async Task Success_and_valid_handles_pass()
    {
        await Assert.That(() =>
        {
            EtwResult.ThrowIfFailed(status: 0, "start the session");
            EtwResult.ThrowIfInvalid(traceHandle: 1);
        }).ThrowsNothing();
    }

    [Test]
    [Arguments(5u, "Could not start the session: access denied. Add your user to 'Performance Log Users' (S-1-5-32-559) or run elevated.")]
    [Arguments(87u, "Could not start the session (error 87).")]
    public async Task A_failed_status_explains_what_could_not_be_done(uint status, string expected)
    {
        await Assert.That(() => EtwResult.ThrowIfFailed(status, "start the session"))
            .Throws<InvalidOperationException>()
            .WithMessage(expected, StringComparison.Ordinal);
    }

    [Test]
    public async Task An_invalid_trace_handle_reports_the_last_win32_error()
    {
        await Assert.That(() =>
            {
                Marshal.SetLastPInvokeError((int)ErrorInvalidHandle);
                EtwResult.ThrowIfInvalid(EtwResult.InvalidProcessTraceHandle);
            })
            .Throws<InvalidOperationException>()
            .WithMessage("Could not open the ETW trace (error 6).", StringComparison.Ordinal);
    }
}
