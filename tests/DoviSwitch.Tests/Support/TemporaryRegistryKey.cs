using Microsoft.Win32;

namespace DoviSwitch.Tests.Support;

/// <summary>A unique, not yet created key under HKCU\Software\DoviSwitch.Tests, deleted with its subkeys on dispose.</summary>
internal sealed class TemporaryRegistryKey : IDisposable
{
    public string Path { get; } = $@"Software\DoviSwitch.Tests\{Guid.NewGuid():N}";

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(Path, throwOnMissingSubKey: false);
    }
}
