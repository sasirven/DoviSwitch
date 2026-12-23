using DoviSwitch.Cli;
using Microsoft.Extensions.Logging;

namespace DoviSwitch.Tests.Cli;

internal sealed class CommandRouterTests
{
    private const string Failure = "Monitor unplugged.";
    private const string ChosenCommandName = "chosen";

    private readonly StringWriter error = new();
    private readonly MockLogger<CommandRouter> logger = Mock.Logger<CommandRouter>();
    private readonly StringWriter output = new();
    private readonly ICommandMock skipped = CommandWithSyntax("skipped", "first");
    private readonly ICommandMock chosen = CommandWithSyntax(ChosenCommandName, "second");
    private readonly ICommandMock shadowed = CommandWithSyntax("shadowed", "third");

    public static IEnumerable<Func<Exception>> ExpectedFailures()
    {
        yield return () => new InvalidOperationException(Failure);
        yield return () => UnknownKey("colour");
        yield return () => new FormatException(Failure);
        yield return () => new IOException(Failure);
    }

    private static ArgumentException UnknownKey(string key)
    {
        return new ArgumentException($"Unknown config key '{key}'.", nameof(key));
    }

    [Test]
    public async Task Executes_the_first_command_that_handles_the_arguments()
    {
        HandleEverything(chosen, shadowed);
        chosen.Execute(Any()).Returns(7);

        var exitCode = CreateRouter().Run([ChosenCommandName]);

        await Assert.That(exitCode).IsEqualTo(7);
        shadowed.Execute(Any()).WasNeverCalled();
    }

    [Test]
    [Arguments(new string[0], 0)]
    [Arguments(new[] { "unknown" }, 2)]
    public async Task Prints_the_usage_of_every_command_when_none_handles_the_arguments(string[] args, int expectedExitCode)
    {
        var exitCode = CreateRouter().Run(args);

        await Assert.That(exitCode).IsEqualTo(expectedExitCode);
        await Assert.That(output.ToString()).IsEqualTo(string.Join(
            Environment.NewLine,
            "DoviSwitch - switches Windows' Dolby Vision mode around video playback.",
            "",
            "  doviswitch skipped   first",
            "  doviswitch chosen    second",
            "  doviswitch shadowed  third",
            ""));
    }

    [Test]
    [MethodDataSource(nameof(ExpectedFailures))]
    public async Task Reports_an_expected_failure_and_returns_1(Exception failure)
    {
        HandleEverything(chosen);
        chosen.Execute(Any()).Throws(failure);

        var exitCode = CreateRouter().Run([ChosenCommandName]);

        await Assert.That(exitCode).IsEqualTo(1);
        await Assert.That(error.ToString()).IsEqualTo(failure.Message + Environment.NewLine);
        logger.VerifyLog(LogLevel.Error, failure.Message, Times.Once);
    }

    [Test]
    public async Task Lets_a_programming_error_crash()
    {
        HandleEverything(chosen);
        chosen.Execute(Any()).Throws<NullReferenceException>();

        await Assert.That(() => CreateRouter().Run([ChosenCommandName])).Throws<NullReferenceException>();
    }

    private static void HandleEverything(params ICommandMock[] commands)
    {
        foreach (var command in commands)
            command.CanHandle(Any()).Returns(value: true);
    }

    private CommandRouter CreateRouter()
    {
        return new CommandRouter([skipped.Object, chosen.Object, shadowed.Object], output, error, logger);
    }

    private static ICommandMock CommandWithSyntax(string syntax, string description)
    {
        var command = ICommand.Mock();
        command.Syntax.Returns(syntax);
        command.Description.Returns(description);
        return command;
    }
}
