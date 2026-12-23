# Security Policy

## Reporting a Vulnerability

Please report security vulnerabilities privately through GitHub's **[Report a vulnerability](https://github.com/sasirven/DoviSwitch/security/advisories/new)** form under the repository's **Security** tab. Do not open public issues for suspected security vulnerabilities.

## Supported Versions

Only the latest release on the `main` branch is actively supported with security updates.

## Security Model & Footprint

DoviSwitch is designed to operate with minimal privileges under the current user account:

- **No elevation required**: `doviswitch.exe` runs with standard user privileges (`asInvoker` in `app.manifest`). The watcher only needs membership in the local **Performance Log Users** group to open its real-time ETW session (`DoviSwitchRealTimeSession`), which consumes a single provider (`DolbyVisionPlugin.dll`, keyword `0x1`) and reads only its diagnostic text and the emitting process ID.
- **P/Invoke hardening**: native library imports are restricted to `System32` via `[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]`, and CsWin32 adds the same attribute to every import it generates.
- **No external processes or IPC**: DoviSwitch starts no child processes and opens no pipes or network sockets.
- **Filesystem footprint**: DoviSwitch writes only its log, within `%APPDATA%\DoviSwitch\` (`doviswitch.log`).
- **Registry footprint** (per-user `HKEY_CURRENT_USER` only):
  - `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\DoviSwitch` (`doviswitch watch install`)
  - `HKCU\Software\DoviSwitch\Monitors` (`doviswitch config set monitors`)
- **Supply chain & release verification**: NuGet audits every direct and transitive dependency at each restore (the .NET 10+ defaults: all packages, every severity), a known vulnerability fails the build (`NU1901`-`NU1904` are errors), and versions are pinned exactly in `Directory.Packages.props`. Every GitHub Action is pinned to a full commit SHA, and the workflows are checked by zizmor, CodeQL and OpenSSF Scorecard. Release tags are cut only after `main` CI passes, and official release archives include SHA-256 checksums (`SHA256SUMS.txt`) and GitHub artifact build provenance attestations:
  ```powershell
  gh attestation verify <file> --repo sasirven/DoviSwitch
  ```
