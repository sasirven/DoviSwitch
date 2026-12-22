# How DoviSwitch Works

This document explains the Windows internals behind DoviSwitch: the undocumented DisplayConfig packets that flip the HDR flavor, and the `DolbyVisionPlugin.dll` ETW provider that reveals which process is rendering Dolby Vision on which monitor.

## 1. Windows DisplayConfig HDR Flavor API

Windows 11 24H2 (starting with build `26100.4202`) added the **"Use Dolby Vision mode"** toggle under **Settings → System → Display → HDR**. While no public SDK header documents this toggle, `SystemSettings.exe` reads and writes it through `DisplayConfigGetDeviceInfo` and `DisplayConfigSetDeviceInfo` (`user32.dll`) using two private `DISPLAYCONFIG_DEVICE_INFO_TYPE` values:

| Operation | Request Type (`int32`) | Packet Size | Payload (Offset 20) |
|---|---|---|---|
| **Get HDR flavor** | `0xFFFFFFD4` (`-44`) | `28` bytes | `uint32`: `1` = `Hdr10`, `2` = `DolbyVision` |
| **Set HDR flavor** | `0xFFFFFFD5` (`-43`) | `24` bytes | `uint32`: target flavor (`1` or `2`) |

### Packet Layout

Every `DISPLAYCONFIG_DEVICE_INFO_HEADER` begins with:
- Offset `0..4`: `type` (`0xFFFFFFD4` or `0xFFFFFFD5`)
- Offset `4..8`: `size` (`28` for get, `24` for set)
- Offset `8..16`: `adapterId` (`LUID` — `LowPart` + `HighPart`)
- Offset `16..20`: `id` (display target ID from `QueryDisplayConfig`)
- Offset `20..24`: `uint32` HDR flavor (`1` = HDR10, `2` = Dolby Vision)
- Offset `24..28` (get only): sent as zero. `SystemSettings.exe` sends 28 bytes; DoviSwitch matches the size and never reads these 4 bytes.

Active display targets are enumerated with `QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS)`.
- If a monitor does not support Dolby Vision (or HDR is off), `DisplayConfigGetDeviceInfo` returns `ERROR_NOT_SUPPORTED` (`50`), which `WindowsDisplay` maps to `Flavor: null`.
- Because `adapterId` (`LUID`) can change across reboots or driver reloads, DoviSwitch identifies monitors by their stable **device path** returned by `DISPLAYCONFIG_TARGET_DEVICE_NAME` (`DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME`).
- DoviSwitch never toggles HDR itself on or off—it only switches the HDR flavor between `Hdr10` (`1`) and `DolbyVision` (`2`).

### Unsupported Windows Builds

The toggle shipped in Windows 11 24H2 (build 26100.4202). On older builds the flavor request fails, so every monitor reports no Dolby Vision support: `doviswitch doctor` says so, and the watcher never switches anything.

### If a Windows Update Breaks the Private Requests

The symptom: Settings still shows *Use Dolby Vision mode*, but `doviswitch doctor` reports no Dolby Vision monitor, or `doviswitch dv on` is rejected. To find the new packets, watch `SystemSettings.exe` while you flip the toggle: break on `user32!DisplayConfigGetDeviceInfo` and `user32!DisplayConfigSetDeviceInfo` (WinDbg, or an API monitor), then compare `type`, `size` and the payload with the table above. Only the two request structs and their type constants in `Platform/Display/WindowsDisplay.cs` encode these values.

## 2. Watcher Lifecycle & Crash Recovery

1. **Stateless startup recovery**: when `doviswitch watch` starts, `WatchEngine.ResetDolbyVisionMonitors()` puts every monitor selected by the `monitors` setting that is still in Dolby Vision back to HDR10. This undoes a previous run that was killed during playback without persisting anything; a monitor excluded by `monitors` keeps whatever mode the user chose.
2. **Only HDR10 monitors are switched**, and only those are restored: a monitor the user put in Dolby Vision while the watcher runs is left alone until the next start.
3. **Verification**: after requesting a switch, `WatchEngine` reads back `IDisplay.GetFlavor(monitor)` to confirm Windows applied the change.
4. **Shared, sticky playback**: a monitor stays in Dolby Vision while at least one Dolby Vision playback targets it. HDR10 is restored only when:
   - The last playback on that monitor ends (`StreamEnding` not followed by `StreamActive` within 5 s),
   - The player window moves to another monitor (the old monitor is restored and the new monitor is switched), or
   - The player process exits, or `watch` shuts down.

Each player process goes through these states in `PlaybackTracker`. Its monitor (every selected monitor until the
plugin reports one) is in Dolby Vision while at least one playback is in *Dolby Vision* or *Ending*; `MonitorChanged`
only updates which monitor that is, in any state:

```mermaid
flowchart LR
    start(( )) -->|first plugin event| idle
    subgraph process [player process]
        idle([Idle]) -->|StreamActive| dv([Dolby Vision])
        dv -->|StreamEnding| ending(["Ending<br/>5 s timer"])
        ending -->|StreamActive| dv
        ending -->|5 s elapsed| idle
    end
    process -.->|process exits| exited((( )))
```

## 3. Real-Time ETW Dolby Vision Detection (`DolbyVisionPlugin.dll`)

Whenever any Media Foundation video player (`Energy Media Player`, `Windows Media Player`, `Films & TV`, `Microsoft Edge`, or `mfpmp.exe` for PlayReady hardware DRM streaming) opens a video stream carrying Dolby Vision metadata, Windows loads `DolbyVisionPlugin.dll` (`DolbyLaboratories.DolbyVisionAccess`) and instantiates `CRendererEffect` (`DolbyVisionMft`).

Crucially, Media Foundation loads `DolbyVisionPlugin.dll` and feeds it Dolby Vision RPUs **even while Windows' "Use Dolby Vision mode" display toggle is currently OFF (`Hdr10`)**, and does **not** load it for standard SDR or HDR10 content.

### Provider GUID & Kernel Filtering

`DolbyVisionPlugin.dll` registers an unmanifested ETW provider via `EventRegister` and writes raw UTF-16 diagnostic strings via `EventWriteString`:

- **Provider GUID**: `{aa87dd56-ed85-4776-9af0-6eff9bdb9c53}`
- **Keyword `0x1`**: `CRendererEffect` / `SettingsHelper` lifecycle and display-change events
- **Keyword `0x10000`**: per-frame `DoviController` / `MetadataProcessor` internal trace (thousands of events/sec)

`Platform/Etw/EtwRealTimeSession` starts a real-time ETW trace session (named `DoviSwitchRealTimeSession`; a session left behind by a crashed run is stopped first via `EtwControllerSession`) (`StartTraceW` / `EnableTraceEx2` / `OpenTraceW` / `ProcessTrace`) with `MatchAnyKeyword = 0x1` and `Level = 4` (`TRACE_LEVEL_INFORMATION`). The Windows kernel filters out `0x10000` and `Level = 5` (`VERBOSE`) events before they ever reach `doviswitch.exe`, resulting in ~1 event every 2 seconds during playback and zero events when idle. Messages from other providers or with unknown text are ignored by `Core/Tracing/DoviTraceParser`.

### Trace Events & State Transitions

1. **Monitor identification & window moves (`DoviEventKind.MonitorChanged`)**:
   - Emitted on stream initialization and immediately whenever the video window moves to another monitor:
     ```text
     [SettingsHelper.cpp:118] GetDisplayMonitorInfo: ---DisplayMonitor--- DeviceId= [\\?\DISPLAY#AUS32F2#5&22b8f9c&3&UID4357#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}], PanelId = [AUS32F2]
     [RendererEffect.cpp:585] CRendererEffect::RuntimeClassInitialize: Attribute change: CURRENT_DISPLAY_PATH_GUID, value = \\?\DISPLAY#...
     ```
   - The `DeviceId` string matches `MonitorInfo.Key` (`DISPLAYCONFIG_TARGET_DEVICE_NAME.monitorDevicePath`) directly, allowing instant `0 ms` monitor switching when a player window is dragged between screens without polling or window hooks.
2. **Active Dolby Vision rendering (`DoviEventKind.StreamActive`)**:
   - Emitted on initialization, output type negotiation, and every **2.0 seconds** (`20,000,000` 100-ns ticks) while frames flow:
     ```text
     [RendererEffect.cpp:323] CRendererEffect::InitDoviComponents: InitDoviComponents
     [RendererEffect.cpp:1081] CRendererEffect::SetOutputType: API End SetOutputType
     [RendererEffect.cpp:1469] CRendererEffect::ProcessInput: 1st call
     [RendererEffect.cpp:1580] CRendererEffect::ProcessInput: displayMode=0
     ```
3. **Instant player exit (`Process.Exited`)**:
   - On a process's first Dolby Vision event, `Core/Watching/PlaybackTracker` subscribes to its `Process.Exited` through `Platform/ProcessExitMonitor`. Closing the player process restores its monitor immediately (`0 ms`). Events from a process that already exited are ignored.
4. **Debounced stream stop (`DoviEventKind.StreamEnding`)**:
   - When playback ends or Media Foundation renegotiates stream types, `DolbyVisionPlugin.dll` emits:
     ```text
     [RendererEffect.cpp:1276] CRendererEffect::ProcessMessage: MFT_MESSAGE_NOTIFY_END_STREAMING
     ```
   - `Core/Watching/PlaybackTracker` schedules a 5-second debounce timer (`TimeProvider.CreateTimer`) on `StreamEnding` and cancels it whenever `StreamActive` arrives for that process. This absorbs transient type renegotiations during startup/window moves as well as episode transitions in autoplay playlists and browser tabs without HDMI black-screen flicker.
