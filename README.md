# DoviSwitch

[![CI](https://github.com/sasirven/DoviSwitch/actions/workflows/ci.yml/badge.svg)](https://github.com/sasirven/DoviSwitch/actions/workflows/ci.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=sasirven_DoviSwitch&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=sasirven_DoviSwitch)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=sasirven_DoviSwitch&metric=coverage)](https://sonarcloud.io/summary/new_code?id=sasirven_DoviSwitch)
[![CodeQL](https://github.com/sasirven/DoviSwitch/actions/workflows/codeql.yml/badge.svg)](https://github.com/sasirven/DoviSwitch/actions/workflows/codeql.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/sasirven/DoviSwitch/badge)](https://scorecard.dev/viewer/?uri=github.com/sasirven/DoviSwitch)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

Automatically turns Windows 11's **"Use Dolby Vision mode"** display toggle on while a Dolby Vision video plays, then restores the previous HDR mode as soon as playback stops, moves to another screen, or the player closes. Runs per-user, event-driven, with no admin rights.

> **Private API disclaimer.** Windows exposes no public API for the Dolby Vision toggle. DoviSwitch uses the undocumented `DisplayConfigGetDeviceInfo` / `DisplayConfigSetDeviceInfo` request packets used by `SystemSettings.exe` (documented in [docs/how-it-works.md](docs/how-it-works.md)). Because this API is undocumented, a Windows or GPU driver update may change it. Every mode change is read back and verified; if a request fails, video playback is unaffected and the error is logged.

## Requirements

- **Windows 11 24H2** (build `26100.4202` or newer) with a Dolby Vision-capable monitor (shows *Use Dolby Vision mode* under **Settings → System → Display → HDR**) and the Microsoft **Dolby Vision Extensions** installed (`DolbyVisionPlugin.dll`).
- Membership in the local **Performance Log Users** (`S-1-5-32-559`) group so the background watcher can open a real-time ETW trace session without administrator elevation. Join it once from an elevated PowerShell (`net localgroup "Performance Log Users" $env:USERNAME /add`), then sign out and back in. `doviswitch doctor` reports whether trace access works.
- A player with a Dolby Vision pipeline on Windows (see [Supported Players](#supported-players)).

## Installation

- **Installer / portable zip**: download from [Releases](../../releases). You can verify release artifacts with `gh attestation verify <file> --repo sasirven/DoviSwitch` or `SHA256SUMS.txt`.
- **WinGet**: `winget install sasirven.DoviSwitch`

After installing, register the background watcher to start at sign-in:

```powershell
doviswitch watch install
```

## CLI Reference

```text
doviswitch doctor                       Check the setup (ETW access, watcher, autostart) and list the monitors
doviswitch dv on|off                    Switch Dolby Vision on or off now (hotkeys, scripts, other players)
doviswitch watch                        Run the watcher in the foreground (Ctrl+C stops it)
doviswitch watch install|uninstall      Start the watcher at sign-in, or stop doing so
doviswitch config set monitors [a,b]    Switch only these monitors (see Configuration)
```

Add `--verbose` to any command to echo the log to the console. Logs are written to
`%APPDATA%\DoviSwitch\doviswitch.log` (automatically rotated at 512 KB); `doviswitch doctor` prints their path.

## How Watcher Mode Works

```mermaid
flowchart LR
    player["Video player<br/>Media Player, Edge, Netflix…"]
    plugin["DolbyVisionPlugin.dll<br/>Media Foundation"]
    watcher["doviswitch watch<br/>per user, no admin"]
    display["Windows DisplayConfig<br/>private HDR flavor request"]
    monitor["Monitor<br/>HDR10 ⇄ Dolby Vision"]

    player -->|Dolby Vision stream| plugin
    plugin -->|"ETW text: monitor, stream start, stream end"| watcher
    player -.->|process exit| watcher
    watcher -->|"set, then read back"| display
    display --> monitor
```

`doviswitch watch install` registers a lightweight background process under your user account (no elevation, event-driven, 0% CPU when idle). It subscribes in real time to the Event Tracing for Windows (ETW) provider inside Windows Media Foundation's Dolby Vision renderer (`DolbyVisionPlugin.dll`, provider `{aa87dd56-ed85-4776-9af0-6eff9bdb9c53}`):

- **Zero-configuration detection**: Media Foundation loads `DolbyVisionPlugin.dll` and initializes `CRendererEffect` whenever a Dolby Vision stream plays—even while Windows' *Use Dolby Vision mode* setting is currently OFF—and does not load it for standard SDR or HDR10 videos. No `ffprobe`, no browser extension, and no app or site allowlists are needed.
- **Instant start & monitor moves (`0 ms`)**: `DolbyVisionPlugin.dll` emits the target monitor's device path (`DeviceId= [\\?\DISPLAY#...]`) on playback start and immediately whenever the video window moves to another monitor. Moving a video to a non-Dolby Vision monitor immediately restores the old monitor to HDR10; moving it back immediately re-enables Dolby Vision.
- **Instant player close (`0 ms`)**: DoviSwitch hooks `Process.Exited` on the rendering process so closing the player restores the monitor immediately.
- **Pause-safe & episode-safe (`5 s` debounce)**: pausing a video keeps Dolby Vision enabled indefinitely. When a stream ends (`MFT_MESSAGE_NOTIFY_END_STREAMING`) while the process remains open (e.g. episode transitions or closing a browser tab), DoviSwitch waits 5 seconds before restoring HDR10 to prevent HDMI black-screen flicker between episodes.
- **Parallel streams**: if multiple Dolby Vision videos play simultaneously on the same monitor, DoviSwitch keeps the monitor in Dolby Vision until the last active stream on that monitor stops, closes, or moves away.
- **Crash recovery**: when the watcher starts, every targeted monitor (see `monitors`) still in Dolby Vision is switched back to HDR10, so a crash during playback is undone at the next start with no state file. To keep a monitor in Dolby Vision permanently, leave it out of `monitors`.

### Stopping the Watcher

The installed watcher runs hidden until you sign out. When you run `doviswitch watch` in a terminal, **Ctrl+C** stops it and restores every monitor it switched to HDR10. If the watcher is killed (Task Manager, `Stop-Process`) or Windows shuts down during playback, a monitor may stay in Dolby Vision until the watcher starts again. At that next start (the next sign-in, or `doviswitch watch`), crash recovery switches it back to HDR10. `doviswitch dv off` restores it immediately.

### Supported Players

Any player or browser that renders through the Windows Media Foundation Dolby Vision pipeline is detected automatically with zero configuration. *Verified* players were tested end to end (start, move to a non-Dolby Vision monitor and back, close); the others use the same pipeline but have not been verified yet.

| Player / Source | Status | Notes |
|---|---|---|
| **Energy Media Player** | Verified | `.mkv`, `.mp4` |
| **Windows Media Player / Films & TV** | Verified | `.mp4` (`dvh1`/`dvhe`); Windows' built-in MKV splitter does not expose Dolby Vision. At the end of a video it shows the first frame paused, so Dolby Vision stays on (like a pause) until you close it or play something else |
| **Microsoft Edge** (local `.mp4`, web streaming) | Not verified | Detected through the same pipeline when Edge plays Dolby Vision |
| **Netflix** (Store app, Edge) | Not verified | Protected playback runs in `mfpmp.exe`, which loads the same plugin; needs a Dolby Vision plan, HEVC + Dolby Vision Extensions and HDCP 2.2 |

## Configuration

There is a single setting: which monitors DoviSwitch switches. By default it is every Dolby Vision monitor. To limit it,
give comma-separated parts of the monitor names that `doviswitch doctor` lists (`*` marks the switched ones):

```powershell
doviswitch config set monitors "PG32UCDM, LG TV"   # only these monitors
doviswitch config set monitors                     # every Dolby Vision monitor again
```

The watcher reads the setting when it starts: restart it (sign out and in) to apply a change. The setting is stored in
the registry, as the `Monitors` multi-string value of `HKEY_CURRENT_USER\Software\DoviSwitch`.

## Building from Source

DoviSwitch is also meant as a small, complete reference for production-grade C# tooling: Native AOT, analyzers with
warnings as errors, architecture tests, end-to-end tests against real ETW sessions, and a hardened supply chain (pinned
actions, CodeQL, OpenSSF Scorecard, build provenance). [CONTRIBUTING.md](CONTRIBUTING.md) explains why each tool is
there.

See [CONTRIBUTING.md](CONTRIBUTING.md) for development setup, static analysis rules, and architecture guidelines, and [docs/architecture.md](docs/architecture.md) + [docs/how-it-works.md](docs/how-it-works.md) for technical internals.

```powershell
dotnet build DoviSwitch.sln -c Release
dotnet test --solution DoviSwitch.sln -c Release
dotnet publish src/DoviSwitch -c Release -r win-x64
```

## License

[GPL-3.0-or-later](LICENSE).
