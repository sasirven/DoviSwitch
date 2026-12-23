# Architecture

`DoviSwitch` is a single Native AOT executable (`src/DoviSwitch`, `net11.0-windows`) organized into layered namespaces
(one folder per namespace). Every type is `internal`; the boundaries are enforced on every test run by
`tests/DoviSwitch.Tests/Platform/ArchitectureTests.cs` (`TngTech.ArchUnitNET.TUnit`).

## Namespace Layout

```text
src/DoviSwitch/
├── Core/          Domain logic and the contracts (seams) it needs from the outside world
│   ├── Display/   Monitors, HDR flavors and the display contracts
│   ├── Tracing/   Dolby Vision plugin trace parsing and the trace session contracts
│   └── Watching/  The watcher: orchestrates the two features above
├── Config/        Configuration model
├── Storage/       Per-user persistence: settings in HKCU\Software\DoviSwitch, log folder in %APPDATA%
├── Logging/       Rotating file logger
├── Cli/           Command router and one ICommand per verb
├── Platform/      Windows adapters: DisplayConfig, ETW, process exit, registry
│   ├── Display/
│   └── Etw/
├── Composition/   Manual dependency wiring (composition root) and its AppEnvironment inputs
├── NativeMethods.txt  Win32 APIs that CsWin32 generates into Windows.Win32 (used by Platform only)
└── Program.cs     Process boundary: builds the production AppEnvironment and the Ctrl+C token
```

### Responsibilities by Layer

- **`DoviSwitch.Core`**: one sub-namespace per feature. `Watching` orchestrates the other two, which never depend
  on it or on each other.
  - `Display`: `IDisplay`, `MonitorInfo`, `HdrFlavor`, `MonitorSelector` (applies the `Monitors`
    setting).
  - `Tracing`: `DoviTraceParser` → `DoviTraceEvent` (`DoviEventKind`: `MonitorChanged`, `StreamActive`,
    `StreamEnding`); any other `DolbyVisionPlugin.dll` message is ignored (`null`). Contracts: `ITraceSession`,
    `ITraceAccessProbe`, `TraceMessageHandler`.
  - `Watching`:
    - `Watcher`: runs the ETW session until cancelled, feeds every trace message to the `PlaybackTracker`, and restores
      every switched monitor on shutdown. Monitors left in Dolby Vision by a killed run are reset to HDR10 before the
      session starts.
    - `PlaybackTracker`: per-process playback state. Hooks process exit on a process's first Dolby Vision event and
      debounces `StreamEnding` by 5 s (`TimeProvider` timer) so episode transitions do not flicker the display.
    - `WatchEngine`: multi-session, per-monitor state machine. A monitor stays in Dolby Vision while at least one
      playback targets it. Crash recovery is stateless: at start, every selected monitor still in Dolby Vision is put
      back to HDR10, so nothing is persisted.
    - Contracts: `IProcessExitMonitor`, `IAutostart`.
- **`DoviSwitch.Config`** – `AppConfig` (`Monitors`).
- **`DoviSwitch.Storage`** – `AppPaths` (`%APPDATA%\DoviSwitch`, the log folder) and `RegistryConfigStore`
  (`HKCU\Software\DoviSwitch`).
- **`DoviSwitch.Logging`** – `FileLoggerProvider`: `doviswitch.log` with 512 KB `.old` rotation. All components log
  through source-generated `[LoggerMessage]` methods.
- **`DoviSwitch.Cli`** – `ICommand`, `CommandRouter` (usage output, expected-error handling) and `Commands/`:
  `DoctorCommand` (setup checks and monitor list), `DvCommand`, `ConfigCommand` (`config set monitors`), `WatchCommand`,
  `AutostartCommand`.
- **`DoviSwitch.Platform`**
  - `Display/`: `WindowsDisplay` (the documented target-name request and the two private flavor requests of the
    Dolby Vision toggle) over the `IDisplayConfigApi` seam, implemented by the thin `User32DisplayConfig` P/Invoke
    shim; `DisplayTarget`.
  - `Etw/`: `EtwRealTimeSession` (the only `unsafe` type: starts the session, enables provider
    `{aa87dd56-ed85-4776-9af0-6eff9bdb9c53}`, decodes `EVENT_RECORD`s), `EtwControllerSession`, `EtwAccessProbe`,
    `EtwProvider`, `EtwResult`.
  - `ProcessExitMonitor` (`Process.Exited`), `RegistryAutostart` (HKCU `Run` key).
- **`DoviSwitch.Composition`**
  - `AppComposition.Run(args, environment, stopping)`: wires concrete `Platform`, `Storage` and `Logging` types into the
    `Core`/`Cli` contracts without reflection or a DI container.
  - `AppEnvironment`: everything that differs between the real process and a test run: `AppPaths`, the user32
    `IDisplayConfigApi`, executable path, console writers, and (as `init` properties with production
    defaults) the plugin trace provider, ETW session names, single-instance mutex name and autostart run key.
- **`Program`** – the only `[ExcludeFromCodeCoverage]` entry point: builds the production `AppEnvironment`
  (`AppPaths.Default`, `User32DisplayConfig`, `Console`) and a Ctrl+C cancellation token, then calls `AppComposition`.
  The end-to-end tests (`tests/DoviSwitch.Tests/EndToEnd`) call `AppComposition.Run` with a test environment instead.

## Enforced Dependency Rules

| Layer | Must never depend on |
|---|---|
| `Core` | `Storage`, `Cli`, `Platform`, `Composition` |
| `Core.Display`, `Core.Tracing` | `Core.Watching` |
| `Config` | `Storage`, `Cli`, `Platform` |
| `Storage` | `Cli`, `Platform` |
| `Cli` | `Platform`, `Composition` |
| `Platform` | `Cli`, `Composition` |
| `Logging` | `Core`, `Platform` |
| Every layer except `Platform` | `Windows.Win32` (the CsWin32-generated Win32 APIs) |

Only `Composition` (and `Program`) references concrete `Platform` types.

## Design Decisions

These choices look unusual at first; each one was measured or weighed against the alternative.

### One Project, Layered by Namespace
DoviSwitch ships as a single Native AOT executable, so it is one project. The layers are namespaces, and
`ArchitectureTests` enforces the rules above as strictly as project references would. Splitting into projects would
force every cross-layer contract to become `public`, add a `.csproj` per layer of a few hundred lines, and buy nothing:
there is no second consumer and builds take seconds.

Split when one of these appears: a second application (e.g. a tray GUI) that reuses `Core`, a NuGet package, separate
owners per layer, or build times that hurt. `Core` + `Config` would move first, since they have no Win32 dependency.

### `internal sealed` by Default
An executable has no public API, so types are `internal` (CA1515). The compiler and analyzers flag unused `internal`
members, which they cannot do for `public` ones. Tests reach internals through `InternalsVisibleTo`. Classes compose
instead of inheriting, so they are `sealed` (CA1852), which also lets the JIT/AOT compiler devirtualize calls.
Members inside an `internal` type are still `public` when they implement the type's contract.

### Manual Composition: No DI Container, No Generic Host
`AppComposition` wires about fifteen objects by hand ("pure DI"). A Native AOT probe measured the alternatives:

| Setup | Executable size |
|---|---|
| Manual composition (current) | 2.50 MB |
| Same graph resolved by `Microsoft.Extensions.DependencyInjection` | 2.50 MB (+3 KB) |
| `Microsoft.Extensions.Hosting` (`Host.CreateApplicationBuilder`) | 4.40 MB (+76%) |

Startup time was the same in all three.

- **No DI container, although it is free.** `Microsoft.Extensions.Logging` already depends on the container
  (`LoggerFactory.Create` builds a `ServiceCollection`), so size is not the reason. Every object is a process-wide
  singleton and most constructors take plain values from `AppEnvironment` (names, paths, writers, the stop token), so
  the registrations would be factory lambdas doing what `AppComposition` does, one indirection later. A missing
  dependency stays a compile error instead of a `BuildServiceProvider` failure. Switch when the graph outgrows one
  readable file, or when scoped lifetimes, decorators or plugin registration appear.
- **No Generic Host.** It is the default .NET answer for a long-running process (the Worker Service template), so it
  was weighed rather than ignored. It brings layered configuration (JSON, environment, command line), console and
  event-log logging, Windows Service integration and hosted-service lifetimes. DoviSwitch uses none of them: it cannot
  run as a Windows Service (DisplayConfig needs the user's session), its one setting is in the registry, only `watch`
  runs for long, and Ctrl+C handling takes ten lines in `Program`. Revisit if several background services or layered
  configuration appear.

### Settings in the Registry Instead of a JSON File
The only setting is a list of monitor names, written by `doviswitch config set monitors`. A `REG_MULTI_SZ` value under
`HKCU\Software\DoviSwitch` stores it with no file format to parse or report errors for, next to the autostart entry, and
the uninstaller removes it. Dropping the JSON file also drops System.Text.Json from the Native AOT image:

| Settings store | Executable size |
|---|---|
| `config.json` (System.Text.Json source generation) | 3.06 MB |
| `HKCU\Software\DoviSwitch` (`Microsoft.Win32.Registry`) | 2.50 MB |

Revisit if settings become numerous or nested, or must be shared across machines: a JSON file is then easier to read,
diff and back up.

### Diagrams in Mermaid, Not an Architecture-as-Code Tool
The diagrams that explain DoviSwitch are about runtime behavior: the event flow in the README and the playback states
in [how-it-works.md](how-it-works.md). They are Mermaid blocks, which GitHub renders with no toolchain. A modeling tool
such as LikeC4 shines with several deployables or teams sharing one model; here it would add a Node toolchain to a .NET
repository and describe the namespace layers a second time, without enforcing them as `ArchitectureTests` does.

### Win32 Interop Generated by CsWin32
The ETW and DisplayConfig calls use the functions and structs CsWin32 generates from Microsoft's Win32 metadata at
build time, instead of hand-written `[LibraryImport]`s writing at hand-computed byte offsets. One of those offsets
(`EVENT_TRACE_PROPERTIES.LoggerNameOffset`, written at 112 instead of 116) was wrong: Windows tolerated it, so no test
failed. With structs, fields are set by name and the compiler computes the layout.

| | Hand-written interop | CsWin32 |
|---|---|---|
| Native AOT executable | 2.50 MB | 2.53 MB (+30 KB) |
| Hand-computed struct offsets and sizes | 29 | 0 |
| Rebuild of the application project | 0.62 s | 0.88 s |

Only the two private flavor requests stay hand-written: Windows metadata does not know them. Their structs in
`WindowsDisplay` reuse the generated `DISPLAYCONFIG_DEVICE_INFO_HEADER`. CsWin32 is still versioned 0.x; pin it and let
Dependabot propose updates like any other package.

### XML Documentation on Contracts
*Clean Code* calls mandatory comments on every function noise, but treats public API documentation as useful. The
public members of `internal` types are the contracts between layers, so:
- **Interface members and other `public` methods** have a full XML doc: `<summary>`, every `<param>`, `<returns>`
  when not `void`, and each `<exception>` callers should expect (RCS1140 enforces the exceptions).
- **Implementations** of an interface or framework member use `/// <inheritdoc />`.
- **`private` members and constructor parameters** have no XML doc; a comment there only explains *why*.
- **Generated Win32 APIs** keep their Win32 names; CsWin32 copies Microsoft's documentation into them.

The compiler's CS1591 only checks externally visible members, so this rule for `internal` types is reviewed by hand.

## Common Contributor Tasks

### Adding a CLI Command
1. Implement `ICommand` in `src/DoviSwitch/Cli/Commands/`, depending on `Core` contracts and `RegistryConfigStore` only.
2. Register it in `AppComposition` (`src/DoviSwitch/Composition/AppComposition.cs`).
3. Add `tests/DoviSwitch.Tests/Cli/<Command>Tests.cs`.

### Supporting a New Windows Display API
If a future Windows build changes the private packets or ships a public API, implement `IDisplay` in
`src/DoviSwitch/Platform/Display/` and choose it in `AppComposition` (by Windows build only if both must coexist).
