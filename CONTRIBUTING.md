# Contributing to DoviSwitch

Thank you for your interest in contributing to DoviSwitch! This guide covers everything you need to build, lint, test, and extend the project.

## Prerequisites

- **.NET 11 SDK** (pinned via `global.json`, rolling forward to the latest feature/patch release). Every project targets `net11.0-windows` (set once in `Directory.Build.props`).
- **Visual Studio C++ Desktop workload** (only required when publishing the Native AOT binary via `dotnet publish`).
- **Membership of the `Performance Log Users` group**, which the watcher itself needs: the ETW and end-to-end tests open real-time trace sessions exactly like `doviswitch watch`. Join it once from an elevated PowerShell with `net localgroup "Performance Log Users" $env:USERNAME /add`, then sign out and back in. Hosted CI runners run elevated, so they need nothing.

## IDE Setup

The repository includes shared configuration for **JetBrains Rider**, **Visual Studio**, and **VS Code**:
- **JetBrains Rider**: `DoviSwitch.sln.DotSettings` enables EditorConfig, Roslyn analyzers, Roslyn code style, and Solution-Wide Analysis. The root `.editorconfig` also carries the `resharper_*` keys Rider needs to agree with the Roslyn rules. A shared `DoviSwitch (watch)` run configuration is included in `.idea/`.
- **VS Code**: `.vscode/` provides recommended extensions (`ms-dotnettools.csdevkit`, `editorconfig.editorconfig`), Roslyn formatting settings, build/test/format tasks, and a launch configuration.
- **Visual Studio**: automatically loads `.editorconfig` and the analyzers configured in `Directory.Build.props`.

## Build, Linter & Formatting

Warnings are treated as errors across both `src/` and `tests/` (`TreatWarningsAsErrors` and `MSBuildTreatWarningsAsErrors`), and code style is enforced at build time (`EnforceCodeStyleInBuild`). The project doubles as a reference for production-grade C# tooling, so every tool has to earn its place:

| Tool | Why it is here |
|---|---|
| .NET SDK analyzers (`AnalysisLevel=latest-all`, `Features=strict`) | Microsoft's baseline: correctness, performance, security, Native AOT and trimming warnings |
| `Meziantou.Analyzer` | Bugs the SDK misses: explicit `StringComparison`/`IFormatProvider`, regex timeouts, `CancellationToken` forwarding. Rules superseded by a CA rule are turned off in `.editorconfig` |
| `Roslynator.Analyzers` | Refactoring suggestions, plus RCS1138/RCS1139/RCS1140 raised to warnings to enforce the XML documentation policy |
| `SonarAnalyzer.CSharp` | The rules of the SonarQube Cloud analysis, reported in the IDE before CI |
| `Microsoft.CodeAnalysis.BannedApiAnalyzers` | Bans the APIs listed in `BannedSymbols.txt` (local time, culture-sensitive comparisons, legacy collections) |
| `TngTech.ArchUnitNET.TUnit` (tests) | Turns the namespace dependency rules of [docs/architecture.md](docs/architecture.md) into failing tests |
| `Microsoft.Windows.CsWin32` | Generates the Win32 functions, structs and constants listed in `src/DoviSwitch/NativeMethods.txt` from Microsoft's metadata at build time, so no struct offset is computed by hand |

Tools that do not apply to this code base are left out on purpose: `Microsoft.VisualStudio.Threading.Analyzers` (the
production code has no `async`) and `Roslynator.Formatting.Analyzers` (`.editorconfig` and `dotnet format` already
own formatting).

Before submitting a pull request, run:

```powershell
# 1. Auto-format, then verify that no style or analyzer suggestion (down to "info") remains
dotnet format DoviSwitch.sln --severity info
dotnet format DoviSwitch.sln --verify-no-changes --severity info

# 2. Build in Release mode (0 warnings, 0 errors required)
dotnet build DoviSwitch.sln -c Release

# 3. Run all tests with coverage (CI requires at least 90% line and branch coverage)
dotnet test --solution DoviSwitch.sln -c Release --coverage --coverage-output-format cobertura --coverage-settings tests/DoviSwitch.Tests/coverage.config

# 4. After changing a PowerShell script (install once: Install-Module PSScriptAnalyzer -Scope CurrentUser)
Invoke-ScriptAnalyzer -Path . -Recurse
```

### EditorConfig Hierarchy

- **Root `.editorconfig`**: defines the C# style rules, naming conventions, and analyzer severities for the entire repository.
- **`tests/.editorconfig`**: inherits from the root `.editorconfig` (`root = false`) and relaxes only rules that do not apply to tests (such as `CA1707` so test methods can use descriptive `snake_case` names, and `MA0004` for `ConfigureAwait`).

## Testing

Tests live in `tests/DoviSwitch.Tests` (one test class per production type, mirroring the `src/` folders) and use:
- **[TUnit](https://tunit.dev)** (`Microsoft.Testing.Platform`) for execution and assertions (`await Assert.That(...)`); prefer `[Arguments]`/`[MethodDataSource]` over repeated tests when the data stays readable.
- **`TUnit.Mocks`** and **`TUnit.Mocks.Logging`** for interface fakes (typed `IXxxMock`) and structured log verification. Hand-written fakes live in `Support/`.
- **`TngTech.ArchUnitNET.TUnit`** (`Platform/ArchitectureTests.cs`) to enforce namespace dependency boundaries.

`coverage.config` measures only `DoviSwitch.dll` and excludes generated code and types marked `[ExcludeFromCodeCoverage]`. That attribute is reserved for the process boundary (`Program`) and the thin `User32DisplayConfig` P/Invoke shim, whose branches depend on physical monitors; each use carries a `Justification`. CI requires at least 90% line and branch coverage: enough to catch untested features without forcing tests that only restate the implementation.

### Test Layers

| Layer | Where | What is real | Runs in CI |
|---|---|---|---|
| Unit | Most folders | One type; collaborators faked (`TUnit.Mocks`, `Support/`) | Yes |
| Integration | `Platform/` | ETW sessions, registry, process exit, user32 display queries (smoke tests) | Yes |
| End to end | `EndToEnd/AppCompositionTests.cs` | Everything from `AppComposition.Run` down: CLI, watcher, ETW sessions, files, registry, process exit, display packet encoding | Yes |
| Real hardware | `tests/RealEnvironment/` | Everything: real players, `DolbyVisionPlugin.dll`, monitors | No (needs a Dolby Vision monitor) |

The end-to-end tests fake only the two things a CI runner lacks, at their lowest seam:
- **The Dolby Vision plugin**: `Support/PluginTraceProvider` writes the plugin's own trace lines through `EventWriteString`, the API `DolbyVisionPlugin.dll` uses, under a unique provider GUID so a watcher installed on the machine never reacts.
- **The screens**: `Support/FakeDisplayConfigApi` stands in for the raw user32 `DisplayConfig` calls (one Dolby Vision monitor, one without).

Each test builds its own `AppEnvironment` (temporary `%APPDATA%` folder, unique ETW session, mutex and registry key names), so tests never touch your configuration or a running watcher.

### Real-Hardware Validation

`tests/RealEnvironment/` checks every watcher scenario on a PC with a Dolby Vision monitor, with no mock. Run it after
changing `WindowsDisplay`, `User32DisplayConfig`, the trace parser or the watcher: see its [README](tests/RealEnvironment/README.md).

## Codebase Structure & Guidelines

Read [docs/architecture.md](docs/architecture.md) and [docs/how-it-works.md](docs/how-it-works.md) before making structural changes:
- **Keep `Core`, `Config`, `Logging`, and `Cli` free of Win32 dependencies**, and `Storage` limited to per-user persistence (its log folder and `HKCU\Software\DoviSwitch`). All other OS interactions belong behind small interfaces declared in `Core`, implemented in `Platform/`, and wired in `Composition/AppComposition.cs`. Process-wide inputs (paths, user32, executable path, names, console writers) come from `Composition/AppEnvironment`, built only by `Program`.
- **Native AOT compatibility**: `DoviSwitch` publishes as a self-contained Native AOT executable (`PublishAot=true`). Avoid runtime reflection; use source generators (`[LoggerMessage]` for logging, CsWin32 for Win32 calls: add the API name to `src/DoviSwitch/NativeMethods.txt`, and `[JsonSerializable]` should JSON ever be needed).
- **Hand-written `unsafe` code** is confined to `Platform/Etw/EtwRealTimeSession.cs` (ETW callbacks hand over raw `EVENT_RECORD` pointers); the CsWin32-generated interop is unsafe internally.
- **Dependencies**: every version is pinned exactly in `Directory.Packages.props` (Central Package Management). NuGet resolves the lowest matching version, so the same versions give the same dependency graph on every machine.

### Code Style

Beyond what the analyzers enforce, the code follows *Clean Code*. Reviewers check these guidelines by hand:
- **Read like an article**: each public method is followed by the private methods it calls, in call order. A helper used by several methods sits after its last caller. Overloads stay together (Sonar S4136); `[LoggerMessage]` declarations and nested types go at the end of the class.
- **Log messages are fragments**, not sentences: no trailing period (`"Process {ProcessId} exited"`).
- **One level of abstraction per method.** Public members have short names; private helpers get longer, more precise names the deeper they go.
- **Smallest visibility that works**: `internal sealed` by default, `private` members unless a test or another type needs them.
- **Comments only explain *why***. Interface members and `public` methods get a full XML doc (`<summary>`, `<param>`,
  `<returns>`, `<exception>`); implementations use `<inheritdoc />`; private members get none. See
  [Design Decisions](docs/architecture.md#design-decisions), which also explains the single project, `internal sealed`
  and the manual composition.
- **Tests**: `snake_case` names describing the behavior, one `[Test]` with `[Arguments]` rows when only the data changes, no conditional logic inside a test.

## Continuous Integration

| Workflow | Trigger | What it does |
|---|---|---|
| `ci.yml` | Pull requests, push to `main`, manual dispatch | PRs run format, build, tests with the 90% coverage gate, optional SonarQube Cloud analysis (internal PRs), Native AOT publish, workflow/script linting (actionlint, zizmor, PSScriptAnalyzer), and dependency review; pushes to `main` run build, tests, coverage, and SonarQube Cloud |
| `bump.yml` | Manual dispatch (`main` only) | Runs Commitizen (with optional dry run, increment override, or prerelease) and pushes the `bump(release):` commit and annotated `v*` tag using the release GitHub App |
| `release.yml` | Push of a `v*` tag | Publishes Native AOT binary (without NuGet cache), packages zip, Inno Setup installer, and SHA256 checksums, then attests provenance, creates the GitHub release, and submits stable releases to WinGet |
| `sonar-fork.yml` | Manual dispatch (`main` only) | Validates an open fork PR, requires approval via the `sonar-fork-review` environment, verifies the checked-out commit matches the reviewed SHA, and runs SonarQube Cloud analysis |
| `codeql.yml` | Push to `main`, pull requests, weekly, manual | CodeQL security analysis of the C# code and the workflows |
| `scorecard.yml` | Push to `main`, weekly, manual | OpenSSF Scorecard supply-chain checks |

Every action is pinned to a full commit SHA and kept current by Dependabot, which waits 7 days before proposing a new version.

## License

By contributing to DoviSwitch, you agree that your contributions will be licensed under the [GPL-3.0-or-later](LICENSE) license.
