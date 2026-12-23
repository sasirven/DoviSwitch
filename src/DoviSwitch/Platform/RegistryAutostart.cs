using DoviSwitch.Core.Watching;
using Microsoft.Win32;

namespace DoviSwitch.Platform;

/// <summary>Starts the watcher at logon through a per-user Run registry key (no admin rights needed).</summary>
internal sealed class RegistryAutostart(string executablePath, string runKeyPath) : IAutostart
{
    public const string UserRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ValueName = "DoviSwitch";

    // conhost --headless runs the console executable without showing a window.
    private string Command => $"conhost.exe --headless \"{executablePath}\" watch";

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(runKeyPath);
            return string.Equals(runKey?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <inheritdoc />
    public void Enable()
    {
        using var runKey = Registry.CurrentUser.CreateSubKey(runKeyPath);
        runKey.SetValue(ValueName, Command);
    }

    /// <inheritdoc />
    public void Disable()
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
        runKey?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
