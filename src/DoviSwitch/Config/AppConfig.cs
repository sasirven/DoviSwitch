namespace DoviSwitch.Config;

internal sealed record AppConfig
{
    /// <summary>Monitor name fragments to switch. Empty = every monitor that reports Dolby Vision.</summary>
    public IReadOnlyList<string> Monitors { get; init; } = [];
}
