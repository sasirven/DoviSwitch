using DoviSwitch.Storage;
using Microsoft.Win32;

namespace DoviSwitch.Tests.Storage;

internal sealed class RegistryConfigStoreTests : IDisposable
{
    private readonly TemporaryRegistryKey key = new();
    private readonly RegistryConfigStore store;

    public RegistryConfigStoreTests()
    {
        store = new RegistryConfigStore(key.Path);
    }

    public void Dispose()
    {
        key.Dispose();
    }

    [Test]
    public async Task Location_is_the_full_key_path()
    {
        await Assert.That(store.Location).IsEqualTo($@"HKEY_CURRENT_USER\{key.Path}");
    }

    [Test]
    public async Task A_missing_key_gives_the_defaults()
    {
        await Assert.That(store.Load()).IsEquivalentTo(new AppConfig());
    }

    [Test]
    [Arguments("PG32,LG")]
    [Arguments("")]
    public async Task Save_writes_a_multi_string_that_loads_back(string names)
    {
        var monitors = names.Split(',', StringSplitOptions.RemoveEmptyEntries);

        store.Save(new AppConfig { Monitors = monitors });

        using var saved = Registry.CurrentUser.OpenSubKey(key.Path);
        await Assert.That(saved?.GetValueKind(RegistryConfigStore.MonitorsValueName)).IsEqualTo(RegistryValueKind.MultiString);
        await Assert.That(store.Load().Monitors).IsEquivalentTo(monitors);
    }

    [Test]
    public async Task A_value_of_another_type_gives_the_defaults()
    {
        using (var created = Registry.CurrentUser.CreateSubKey(key.Path))
            created.SetValue(RegistryConfigStore.MonitorsValueName, "PG32");

        await Assert.That(store.Load().Monitors).IsEmpty();
    }
}
