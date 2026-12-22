using DoviSwitch.Cli.Commands;

namespace DoviSwitch.Tests.Cli;

internal sealed class AutostartCommandTests
{
    private readonly IAutostartMock autostart = IAutostart.Mock();
    private readonly StringWriter output = new();

    [Test]
    public async Task Usage_documents_the_handled_syntax()
    {
        var command = CreateCommand();

        await Assert.That(command.Syntax).IsEqualTo("watch install|uninstall");
        await Assert.That(command.Description).IsNotNullOrWhiteSpace();
    }

    [Test]
    [Arguments(new[] { "watch", "install" }, true)]
    [Arguments(new[] { "watch", "uninstall" }, true)]
    [Arguments(new[] { "watch" }, false)]
    [Arguments(new[] { "watch", "other" }, false)]
    public async Task Handles_watch_install_and_uninstall(string[] args, bool expected)
    {
        await Assert.That(CreateCommand().CanHandle(args)).IsEqualTo(expected);
    }

    [Test]
    public async Task Install_enables_the_autostart()
    {
        var exitCode = CreateCommand().Execute(["watch", "install"]);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output.ToString()).Contains("Watcher will start at logon");
        autostart.Enable().WasCalled(Times.Once);
        autostart.Disable().WasNeverCalled();
    }

    [Test]
    public async Task Uninstall_disables_the_autostart()
    {
        var exitCode = CreateCommand().Execute(["watch", "uninstall"]);

        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output.ToString()).Contains("Watcher autostart removed.");
        autostart.Disable().WasCalled(Times.Once);
        autostart.Enable().WasNeverCalled();
    }

    private AutostartCommand CreateCommand()
    {
        return new AutostartCommand(autostart.Object, output);
    }
}
