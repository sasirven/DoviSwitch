using DoviSwitch.Platform;
using DoviSwitch.Platform.Display;
using DoviSwitch.Platform.Etw;
using DoviSwitch.Storage;

namespace DoviSwitch.Composition;

/// <summary>
///     What the app takes from the machine and the process. Defaults are the production names; end-to-end tests
///     override them (and fake the screen) so they never touch the installed watcher.
/// </summary>
internal sealed record AppEnvironment(
    AppPaths Paths,
    IDisplayConfigApi DisplayConfig,
    string ExecutablePath,
    TextWriter Out,
    TextWriter Error)
{
    /// <summary>The provider registered by <c>DolbyVisionPlugin.dll</c>: {aa87dd56-ed85-4776-9af0-6eff9bdb9c53}.</summary>
    public EtwProvider TraceProvider { get; init; } = new(
        new Guid(0xaa87dd56, 0xed85, 0x4776, 0x9a, 0xf0, 0x6e, 0xff, 0x9b, 0xdb, 0x9c, 0x53),
        Level: 4,
        Keywords: 0x1);

    public string TraceSessionName { get; init; } = "DoviSwitchRealTimeSession";

    public string ProbeSessionName { get; init; } = "DoviSwitchDoctorProbe";

    public string SingleInstanceName { get; init; } = "DoviSwitch.Watch";

    public string AutostartRunKeyPath { get; init; } = RegistryAutostart.UserRunKeyPath;

    public string ConfigKeyPath { get; init; } = RegistryConfigStore.DefaultKeyPath;
}
