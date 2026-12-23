using DoviSwitch.Config;
using Microsoft.Win32;

namespace DoviSwitch.Storage;

/// <summary>Keeps the configuration as values of a per-user registry key (no admin rights, no file format to parse).</summary>
internal sealed class RegistryConfigStore(string keyPath)
{
    public const string DefaultKeyPath = @"Software\DoviSwitch";
    public const string MonitorsValueName = "Monitors";

    /// <summary>Gets the full path of the configuration key, as shown by regedit.</summary>
    public string Location => $@"HKEY_CURRENT_USER\{keyPath}";

    /// <summary>Loads the configuration.</summary>
    /// <returns>The saved configuration, or the defaults when nothing is saved yet.</returns>
    public AppConfig Load()
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
        return new AppConfig { Monitors = key?.GetValue(MonitorsValueName) as string[] ?? [] };
    }

    /// <summary>Saves the configuration, creating the key when needed.</summary>
    /// <param name="config">Configuration to save.</param>
    public void Save(AppConfig config)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath);
        key.SetValue(MonitorsValueName, config.Monitors.ToArray(), RegistryValueKind.MultiString);
    }
}
