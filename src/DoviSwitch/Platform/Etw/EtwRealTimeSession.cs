using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using DoviSwitch.Core.Tracing;
using Windows.Win32;
using Windows.Win32.System.Diagnostics.Etw;

namespace DoviSwitch.Platform.Etw;

/// <summary>Consumes one ETW provider in real time. The only unsafe code of the application.</summary>
[SuppressMessage(
    "Security",
    "S6640:Make sure that using \"unsafe\" is safe here",
    Justification = "Accepted: ETW hands raw EVENT_RECORD pointers to the callback; reads stay within UserDataLength.")]
internal sealed unsafe class EtwRealTimeSession(string sessionName, EtwProvider provider) : ITraceSession
{
    /// <inheritdoc />
    public void Run(TraceMessageHandler onMessage, CancellationToken cancellationToken)
    {
        using var session = EtwControllerSession.Start(sessionName);
        session.EnableProvider(provider);
        ConsumeEvents(new EventSink(onMessage), cancellationToken);
    }

    private void ConsumeEvents(EventSink sink, CancellationToken cancellationToken)
    {
        using var sinkHandle = new GCHandle<EventSink>(sink);
        var traceHandle = OpenRealTimeTrace(GCHandle<EventSink>.ToIntPtr(sinkHandle));
        sink.TraceHandle = traceHandle;
        try
        {
            using var cancellation = cancellationToken.Register(sink.CloseTrace);
            // Returns once the trace is closed: on cancellation or after a handler failure.
            _ = PInvoke.ProcessTrace([traceHandle], StartTime: null, EndTime: null);
        }
        finally
        {
            sink.CloseTrace();
        }

        sink.ThrowIfHandlerFailed();
    }

    private PROCESSTRACE_HANDLE OpenRealTimeTrace(nint context)
    {
        // Strings are null-terminated in memory, as LoggerName requires.
        fixed (char* sessionNamePointer = &sessionName.GetPinnableReference())
        {
            var logfile = new EVENT_TRACE_LOGFILEW
            {
                LoggerName = sessionNamePointer,
                Anonymous1 = { ProcessTraceMode = PInvoke.PROCESS_TRACE_MODE_REAL_TIME | PInvoke.PROCESS_TRACE_MODE_EVENT_RECORD },
                Anonymous2 = { EventRecordCallback = &OnEventRecord },
                Context = (void*)context,
            };
            var traceHandle = PInvoke.OpenTrace(ref logfile);
            EtwResult.ThrowIfInvalid(traceHandle.Value);
            return traceHandle;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnEventRecord(EVENT_RECORD* eventRecord)
    {
        var sink = GCHandle<EventSink>.FromIntPtr((nint)eventRecord->UserContext).Target;
        sink.Deliver(eventRecord->EventHeader.ProcessId, ReadUserDataAsText(eventRecord));
    }

    private static ReadOnlySpan<char> ReadUserDataAsText(EVENT_RECORD* eventRecord)
    {
        // DolbyVisionPlugin.dll logs with EventWriteString: the payload is a null-terminated UTF-16 string.
        return new ReadOnlySpan<char>(eventRecord->UserData, eventRecord->UserDataLength / sizeof(char)).TrimEnd('\0');
    }

    /// <summary>
    ///     Forwards the messages of the session's only provider to the handler; exceptions must not unwind through native
    ///     ETW frames.
    /// </summary>
    private sealed class EventSink(TraceMessageHandler onMessage)
    {
        private ExceptionDispatchInfo? handlerFailure;

        /// <summary>Gets or sets the handle returned by <c>OpenTrace</c>.</summary>
        public PROCESSTRACE_HANDLE TraceHandle { get; set; }

        /// <summary>Passes one message to the handler; a failure closes the trace and is kept for <see cref="ThrowIfHandlerFailed" />.</summary>
        /// <param name="processId">Process that emitted the event.</param>
        /// <param name="message">Decoded event payload.</param>
        [SuppressMessage(
            "Design",
            "CA1031:Do not catch general exception types",
            Justification = "Must not unwind into native code; rethrown after the trace closes.")]
        public void Deliver(uint processId, ReadOnlySpan<char> message)
        {
            try
            {
                onMessage(processId, message);
            }
            catch (Exception ex)
            {
                handlerFailure ??= ExceptionDispatchInfo.Capture(ex);
                CloseTrace();
            }
        }

        /// <summary>Closes the trace, which makes <c>ProcessTrace</c> return.</summary>
        public void CloseTrace()
        {
            // Closing twice is harmless: the second call just fails with ERROR_INVALID_HANDLE.
            _ = PInvoke.CloseTrace(TraceHandle);
        }

        /// <summary>Rethrows the handler failure, if any, with its original stack trace.</summary>
        public void ThrowIfHandlerFailed()
        {
            if (handlerFailure is { } failure)
                failure.Throw();
        }
    }
}
