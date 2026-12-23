namespace DoviSwitch.Core.Watching;

/// <summary>Starts the watcher automatically when the user logs on.</summary>
internal interface IAutostart
{
    /// <summary>Gets a value indicating whether this executable is registered to start the watcher at logon.</summary>
    bool IsEnabled { get; }

    /// <summary>Registers the watcher to start at logon, replacing any previous registration.</summary>
    void Enable();

    /// <summary>Removes the logon registration; does nothing when there is none.</summary>
    void Disable();
}
