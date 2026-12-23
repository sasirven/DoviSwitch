namespace DoviSwitch.Core.Tracing;

/// <summary>Checks the permission the watcher needs before it is started.</summary>
internal interface ITraceAccessProbe
{
    /// <summary>Tries to start and stop a throw-away trace session.</summary>
    /// <returns><see langword="true" /> when the current user may start a trace session.</returns>
    bool CanStartSession();
}
