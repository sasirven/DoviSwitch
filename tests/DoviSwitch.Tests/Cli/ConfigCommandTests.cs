using DoviSwitch.Cli.Commands;
using DoviSwitch.Storage;

namespace DoviSwitch.Tests.Cli;

internal sealed class ConfigCommandTests : IDisposable
{
    private readonly TemporaryRegistryKey settingsKey = new();
    private readonly StringWriter output = new();
    private readonly RegistryConfigStore store;

    public ConfigCommandTests()
    {
        store = new RegistryConfigStore(settingsKey.Path);
    }

    public void Dispose()
    {
        settingsKey.Dispose();
        output.Dispose();
    }

    [Test]
    public async Task Usage_documents_the_handled_syntax()
    {
        var command = CreateCommand();

        await Assert.That(command.Syntax).IsEqualTo("config set monitors [a,b]");
        await Assert.That(command.Description).IsNotNullOrWhiteSpace();
    }

    [Test]
    [Arguments(new[] { "config", "set", "monitors", "PG32" }, true)]
    [Arguments(new[] { "config", "set", "monitors" }, true)]
    [Arguments(new[] { "config", "set", "enabled", "false" }, false)]
    [Arguments(new[] { "config", "show" }, false)]
    [Arguments(new[] { "config" }, false)]
    public async Task Handles_only_set_monitors(string[] args, bool expected)
    {
        await Assert.That(CreateCommand().CanHandle(args)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(new[] { "config", "set", "monitors", " PG32 , ,LG OLED," }, new[] { "PG32", "LG OLED" }, "PG32, LG OLED")]
    [Arguments(new[] { "config", "set", "monitors", "" }, new string[0], "every Dolby Vision monitor")]
    [Arguments(new[] { "config", "set", "monitors" }, new string[0], "every Dolby Vision monitor")]
    public async Task Set_monitors_saves_the_trimmed_non_empty_names(string[] args, string[] expected, string described)
    {
        var exitCode = CreateCommand().Execute(args);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(store.Load().Monitors).IsEquivalentTo(expected);
        await Assert.That(output.ToString())
            .IsEqualTo($"monitors = {described} (applies when the watcher starts){Environment.NewLine}");
    }

    private ConfigCommand CreateCommand()
    {
        return new ConfigCommand(store, output);
    }
}
