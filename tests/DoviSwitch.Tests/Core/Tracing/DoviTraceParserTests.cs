namespace DoviSwitch.Tests.Core.Tracing;

internal sealed class DoviTraceParserTests
{
    [Test]
    [Arguments(TraceLines.StreamStart, DoviEventKind.StreamActive)]
    [Arguments(TraceLines.OutputTypeSet, DoviEventKind.StreamActive)]
    [Arguments("[RendererEffect.cpp:900] CRendererEffect::ProcessInput: frame 42", DoviEventKind.StreamActive)]
    [Arguments(TraceLines.StreamEnd, DoviEventKind.StreamEnding)]
    public async Task Classifies_stream_messages(string message, DoviEventKind expected)
    {
        await Assert.That(DoviTraceParser.Parse(message)).IsEqualTo(new DoviTraceEvent(expected));
    }

    [Test]
    [Arguments(@"GetDisplayMonitorInfo: DeviceId= [\\?\DISPLAY#AUS32A1#5&1&UID4353], PanelId = [X]", @"\\?\DISPLAY#AUS32A1#5&1&UID4353")]
    [Arguments("GetDisplayMonitorInfo: DeviceId= [ padded ]", "padded")]
    [Arguments("CURRENT_DISPLAY_PATH_GUID, value = {1234-ab}, other = 1", "{1234-ab}")]
    [Arguments("CURRENT_DISPLAY_PATH_GUID, value = {1234-ab} ", "{1234-ab}")]
    public async Task Reads_the_monitor_key(string message, string expectedKey)
    {
        await Assert.That(DoviTraceParser.Parse(message))
            .IsEqualTo(new DoviTraceEvent(DoviEventKind.MonitorChanged, expectedKey));
    }

    [Test]
    [Arguments(TraceLines.Unrelated)]
    [Arguments("")]
    [Arguments("GetDisplayMonitorInfo: DeviceId= [unterminated")]
    [Arguments("GetDisplayMonitorInfo: DeviceId= []")]
    [Arguments("CURRENT_DISPLAY_PATH_GUID, value = , other = 1")]
    public async Task Ignores_unrelated_messages_and_monitor_keys_that_cannot_be_read(string message)
    {
        await Assert.That(DoviTraceParser.Parse(message)).IsNull();
    }
}
