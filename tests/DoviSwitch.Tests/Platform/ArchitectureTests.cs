using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using ArchUnitNET.TUnit;

namespace DoviSwitch.Tests.Platform;

/// <summary>One project, strict layers: these rules are what a multi-project split would enforce.</summary>
internal sealed class ArchitectureTests
{
    private const string Root = "DoviSwitch";

    private static readonly Architecture App = new ArchLoader()
        .LoadAssemblies(typeof(AppConfig).Assembly)
        .Build();

    [Test]
    [Arguments("Core", "Storage")]
    [Arguments("Core", "Cli")]
    [Arguments("Core", "Platform")]
    [Arguments("Core", "Composition")]
    [Arguments("Config", "Storage")]
    [Arguments("Config", "Cli")]
    [Arguments("Config", "Platform")]
    [Arguments("Storage", "Cli")]
    [Arguments("Storage", "Platform")]
    [Arguments("Cli", "Platform")]
    [Arguments("Cli", "Composition")]
    [Arguments("Platform", "Cli")]
    [Arguments("Platform", "Composition")]
    [Arguments("Logging", "Core")]
    [Arguments("Logging", "Platform")]
    [Arguments("Core.Display", "Core.Watching")]
    [Arguments("Core.Tracing", "Core.Watching")]
    public void A_layer_does_not_depend_on_a_forbidden_layer(string layer, string forbidden)
    {
        ArchRuleDefinition.Types()
            .That().ResideInNamespaceMatching(NamespacePattern(layer))
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(NamespacePattern(forbidden))
            .WithoutRequiringPositiveResults()
            .Check(App);
    }

    [Test]
    public void Only_the_platform_layer_calls_win32()
    {
        ArchRuleDefinition.Types()
            .That().ResideInNamespaceMatching($@"^{Root}(\.|$)")
            .And().DoNotResideInNamespaceMatching(NamespacePattern("Platform"))
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceMatching(@"^Windows\.Win32(\.|$)")
            .Check(App);
    }

    private static string NamespacePattern(string layer) => $@"^{Regex.Escape($"{Root}.{layer}")}(\.|$)";
}
