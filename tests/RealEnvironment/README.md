# Real-environment test

End-to-end validation on real hardware with no mocks: real players, `DolbyVisionPlugin.dll`, ETW and monitors. CI
cannot run it (no Dolby Vision monitor), so run it after changing `WindowsDisplay`, `User32DisplayConfig`, the trace
parser or the watcher.

| File                       | Purpose                                                                        |
|----------------------------|--------------------------------------------------------------------------------|
| `Test-RealEnvironment.ps1` | Plays the clips and checks every watcher scenario                              |
| `dolby-vision.mp4`         | 20 s synthetic Dolby Vision profile 8.1 clip (`dvh1`)                          |
| `hdr10.mp4`                | The same picture without Dolby Vision metadata (must not trigger Dolby Vision) |
| `New-TestClips.ps1`        | Regenerates both clips                                                         |

## Running

Requirements: a Dolby Vision monitor in HDR10, the Dolby Vision Extensions, a Media Foundation player as the default
`.mp4` app (Media Player, Films & TV, EnergyPlayer) and no media player already open.

```powershell
dotnet publish src/DoviSwitch -c Release -r win-x64 -o artifacts/dist
./tests/RealEnvironment/Test-RealEnvironment.ps1 -Executable ./artifacts/dist/doviswitch.exe
```

Keep the player window on the Dolby Vision monitor. The script starts a watcher if none runs, always closes its players
and leaves the monitors in HDR10, and exits with 1 when a scenario fails.

| Scenario                                      | Expected                               |
|-----------------------------------------------|----------------------------------------|
| Dolby Vision clip                             | The monitor switches to Dolby Vision   |
| Closing the player                            | HDR10 returns at once                  |
| HDR10 clip                                    | The monitor stays in HDR10             |
| Moving the player to another monitor and back | HDR10, then Dolby Vision again         |
| End of playback, player left open             | HDR10 after the 5 s debounce           |
| Two players                                   | Dolby Vision until the last one closes |

Results are `PASS`, `FAIL`, `SKIP` (not testable on this setup: single monitor, single-instance player) or `INFO`
(player-specific behaviour: Media Player shows the first frame paused at the end, so HDR10 returns when it closes).

## Clips

They contain only generated SMPTE colour bars: no copyrighted content, safe to redistribute. The `dvh1` sample entry
matters: Media Foundation loads `DolbyVisionPlugin.dll` for it, not for `hvc1`/`hev1`.

`New-TestClips.ps1` regenerates them deterministically. It needs `ffmpeg` (libx265) and GPAC `MP4Box` on `PATH`
(`winget install Gyan.FFmpeg GPAC.GPAC`) and downloads [dovi_tool](https://github.com/quietvoid/dovi_tool) (MIT),
checked against a pinned SHA-256:

1. ffmpeg encodes the colour bars as HDR10 (BT.2020, PQ, mastering display and MaxCLL metadata).
2. `dovi_tool generate` creates a profile 8.1 RPU per frame and `dovi_tool inject-rpu` adds it to the stream.
3. `MP4Box` muxes it with `dvp=f8.1`, which forces the `dvh1` entry and the `dvcC` configuration box.
