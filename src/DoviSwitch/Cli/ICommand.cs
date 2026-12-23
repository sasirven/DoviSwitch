namespace DoviSwitch.Cli;

/// <summary>One CLI verb: its help lines, the arguments it accepts, and what it does.</summary>
internal interface ICommand
{
    /// <summary>Gets the arguments after <c>doviswitch</c> that this command accepts, shown in the help.</summary>
    string Syntax { get; }

    /// <summary>Gets what this command does, shown next to its syntax in the help.</summary>
    string Description { get; }

    /// <summary>Tells whether this command accepts <paramref name="args" />.</summary>
    /// <param name="args">Command-line arguments without global flags.</param>
    /// <returns><see langword="true" /> when the arguments match this command's syntax.</returns>
    bool CanHandle(IReadOnlyList<string> args);

    /// <summary>Executes the command; only called when <see cref="CanHandle" /> returned <see langword="true" />.</summary>
    /// <param name="args">Command-line arguments without global flags.</param>
    /// <returns>Process exit code.</returns>
    int Execute(IReadOnlyList<string> args);
}
