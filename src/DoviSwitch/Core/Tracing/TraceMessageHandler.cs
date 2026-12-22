namespace DoviSwitch.Core.Tracing;

/// <summary>Receives one UTF-16 trace message emitted by <paramref name="processId" />.</summary>
/// <param name="processId">Process that emitted the message.</param>
/// <param name="message">Message text, valid only during the call.</param>
internal delegate void TraceMessageHandler(uint processId, ReadOnlySpan<char> message);
