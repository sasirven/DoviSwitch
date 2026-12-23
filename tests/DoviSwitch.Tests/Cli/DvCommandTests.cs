using DoviSwitch.Cli.Commands;
using DoviSwitch.Storage;

namespace DoviSwitch.Tests.Cli;

internal sealed class DvCommandTests : IDisposable
{
    private readonly TemporaryRegistryKey settingsKey = new();
    private readonly FakeDisplay display = new(
        new MonitorInfo("a", "PG32UCDM", HdrFlavor.Hdr10),
        new MonitorInfo("b", "Office", Flavor: null));

    private readonly StringWriter output = new();

    public void Dispose()
    {
        settingsKey.Dispose();
        output.Dispose();
    }

    [Test]
    public async Task Usage_documents_the_handled_syntax()
    {
        var command = CreateCommand(new AppConfig());

        await Assert.That(command.Syntax).IsEqualTo("dv on|off");
        await Assert.That(command.Description).IsNotNullOrWhiteSpace();
    }

    [Test]
    [Arguments(new[] { "dv", "on" }, true)]
    [Arguments(new[] { "dv", "maybe" }, true)]
    [Arguments(new[] { "dv" }, false)]
    [Arguments(new[] { "dv", "on", "now" }, false)]
    public async Task Handles_dv_with_one_state(string[] args, bool expected)
    {
        await Assert.That(CreateCommand(new AppConfig()).CanHandle(args)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("on", HdrFlavor.DolbyVision)]
    [Arguments("off", HdrFlavor.Hdr10)]
    public async Task Switches_every_capable_monitor(string state, HdrFlavor expected)
    {
        var exitCode = CreateCommand(new AppConfig()).Execute(["dv", state]);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(display.Requests).IsEquivalentTo([("a", expected)]);
        await Assert.That(output.ToString()).IsEqualTo($"PG32UCDM: {expected}{Environment.NewLine}");
    }

    [Test]
    public async Task Fails_when_no_configured_monitor_is_capable()
    {
        var exitCode = CreateCommand(new AppConfig { Monitors = ["office"] }).Execute(["dv", "on"]);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(display.Requests).IsEmpty();
    }

    [Test]
    public async Task Rejects_an_unknown_state()
    {
        await Assert.That(() => CreateCommand(new AppConfig()).Execute(["dv", "maybe"]))
            .Throws<ArgumentException>().WithMessageContaining("Use 'dv on' or 'dv off'.", StringComparison.Ordinal);
    }

    private DvCommand CreateCommand(AppConfig config)
    {
        var store = new RegistryConfigStore(settingsKey.Path);
        store.Save(config);
        return new DvCommand(store, display, output);
    }
}
