# AGENTS.md

Instructions for AI coding agents. Humans: see [CONTRIBUTING.md](CONTRIBUTING.md), which this file summarizes.

DoviSwitch is a Windows 11 Native AOT command-line tool (.NET 11, C# 15) whose background watcher turns on
"Use Dolby Vision mode" while Dolby Vision content plays, driven by the ETW events of `DolbyVisionPlugin.dll`.
Read [docs/architecture.md](docs/architecture.md) before moving code between folders.

## Commands

```powershell
dotnet format DoviSwitch.sln --severity info                      # fix style and analyzer findings
dotnet build DoviSwitch.sln -c Release                            # must give 0 warnings (warnings are errors)
dotnet test --solution DoviSwitch.sln -c Release --coverage --coverage-output-format cobertura --coverage-settings tests/DoviSwitch.Tests/coverage.config
```

ETW, end-to-end, and architecture tests need the current user in **Performance Log Users**; they create real trace
sessions. On Linux or WSL, call the Windows `dotnet.exe`: the project targets `net11.0-windows`.

## Rules That CI Enforces

- `dotnet format --verify-no-changes --severity info` passes and the build has no warnings.
- `Invoke-ScriptAnalyzer -Path . -Recurse` reports nothing for the PowerShell scripts.
- **At least 90% line and branch coverage.** `[ExcludeFromCodeCoverage]` is reserved for `Program` and
  `User32DisplayConfig`.
- Namespace boundaries in `tests/DoviSwitch.Tests/Platform/ArchitectureTests.cs`: `Core` never sees `Platform`,
  `Storage`, `Cli` or `Composition`; inside `Core`, only `Watching` combines `Display` and `Tracing`; only `Platform`
  uses the CsWin32-generated `Windows.Win32` APIs.
- Native AOT: no runtime reflection. Use `[LoggerMessage]` (`[JsonSerializable]` if JSON returns). Win32 calls come from
  CsWin32: add the API name to `src/DoviSwitch/NativeMethods.txt` instead of writing a `[LibraryImport]`.
- Package versions go in `Directory.Packages.props` only, never in a `.csproj`.

## Conventions

- Follow the **Code Style** section of CONTRIBUTING.md: public method first, its private helpers right after in call
  order (a helper shared by several methods goes after its last caller; overloads stay together); one level of
  abstraction per method; `internal sealed` and the smallest visibility that works; `[LoggerMessage]` texts are
  fragments without a trailing period. No test checks these: keep them by hand.
- Interface members and `public` methods carry a full XML doc (summary, every param, returns, thrown exceptions);
  implementations use `/// <inheritdoc />`; private members get no XML doc.
- Keep the single project, manual composition and `internal sealed` types; `docs/architecture.md` (Design Decisions)
  explains why and when to revisit them.
- Tests are TUnit (`await Assert.That(...)`), mirror the `src/` folders, use `snake_case` names, and prefer one
  `[Test]` with `[Arguments]` rows over near-duplicate tests. Hand-written fakes live in `tests/DoviSwitch.Tests/Support`.
- Every OS call sits behind a `Core` interface, implemented in `Platform/` and wired in `Composition/AppComposition.cs`.
- Display or ETW changes also need `tests/RealEnvironment` run on a Dolby Vision PC; say so if you could not run it.
