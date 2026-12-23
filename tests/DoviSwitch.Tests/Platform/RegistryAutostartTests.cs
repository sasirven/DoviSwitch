using DoviSwitch.Platform;
using Microsoft.Win32;

namespace DoviSwitch.Tests.Platform;

internal sealed class RegistryAutostartTests : IDisposable
{
    private const string ExecutablePath = @"C:\Program Files\DoviSwitch\doviswitch.exe";
    private const string TestsKeyPath = @"Software\DoviSwitch.Tests";

    private readonly string runKeyPath = $@"{TestsKeyPath}\{Guid.NewGuid():N}";

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(runKeyPath, throwOnMissingSubKey: false);
    }

    [Test]
    public async Task Enable_registers_the_headless_watcher()
    {
        new RegistryAutostart(ExecutablePath, runKeyPath).Enable();

        await Assert.That(ReadRunValue()).IsEqualTo($"conhost.exe --headless \"{ExecutablePath}\" watch");
    }

    [Test]
    public async Task IsEnabled_only_while_this_executable_is_registered()
    {
        var autostart = new RegistryAutostart(ExecutablePath, runKeyPath);
        var beforeEnable = autostart.IsEnabled;
        autostart.Enable();
        var afterEnable = autostart.IsEnabled;
        var forOtherExecutable = new RegistryAutostart(@"D:\Old\doviswitch.exe", runKeyPath).IsEnabled;
        autostart.Disable();

        await Assert.That(beforeEnable).IsFalse();
        await Assert.That(afterEnable).IsTrue();
        await Assert.That(forOtherExecutable).IsFalse();
        await Assert.That(autostart.IsEnabled).IsFalse();
    }

    [Test]
    public async Task Disable_is_idempotent_and_removes_the_registration()
    {
        var autostart = new RegistryAutostart(ExecutablePath, runKeyPath);
        autostart.Enable();

        autostart.Disable();
        autostart.Disable();

        await Assert.That(ReadRunValue()).IsNull();
    }

    private object? ReadRunValue()
    {
        using var runKey = Registry.CurrentUser.OpenSubKey(runKeyPath);
        return runKey?.GetValue(RegistryAutostart.ValueName);
    }

    [Test]
    public async Task Disable_without_run_key_does_nothing()
    {
        new RegistryAutostart(ExecutablePath, runKeyPath).Disable();

        await Assert.That(Registry.CurrentUser.OpenSubKey(runKeyPath)).IsNull();
    }
}
