namespace DoviSwitch.Core.Tracing;

/// <summary>A live stream of Dolby Vision renderer trace messages.</summary>
internal interface ITraceSession
{
    /// <summary>Delivers every trace message to <paramref name="onMessage" /> until canceled.</summary>
    /// <param name="onMessage">Handler called for each message.</param>
    /// <param name="cancellationToken">Stops the session.</param>
    /// <exception cref="InvalidOperationException">The session cannot be started.</exception>
    void Run(TraceMessageHandler onMessage, CancellationToken cancellationToken);
}
