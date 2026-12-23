<#
.SYNOPSIS
    Validates DoviSwitch end to end on real hardware: no mocks, real players, DolbyVisionPlugin.dll, ETW and monitors.

.DESCRIPTION
    Plays the synthetic clips next to this script with the default .mp4 player (it must be a Media Foundation player such
    as Media Player, Films & TV or EnergyPlayer) and reads the Dolby Vision monitor through 'doviswitch doctor'.
    Needs a Dolby Vision capable monitor in HDR10, the player opening on it, no player already running, and a watcher
    (one is started from -Executable when none runs). Always closes its players and leaves the monitors in HDR10.
    Results are PASS, FAIL, SKIP (not testable here) or INFO (player-specific behaviour, see the detail).
    Exits with 1 when a scenario fails.

.EXAMPLE
    ./tests/RealEnvironment/Test-RealEnvironment.ps1 -Executable ./artifacts/dist/doviswitch.exe
#>
# The timeouts are read by the scenario functions, which the analyzer does not follow.
[Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSReviewUnusedParameter', '', Justification = 'Used in functions.')]
[CmdletBinding()]
param(
    [string] $Executable = $(if (Get-Command doviswitch -ErrorAction SilentlyContinue) { 'doviswitch' } else { "$env:LOCALAPPDATA\Programs\DoviSwitch\doviswitch.exe" }),
    [int] $SwitchTimeoutSeconds = 20,
    [int] $InstantRestoreSeconds = 3,
    [int] $DebounceSeconds = 5,
    [int] $ClipSeconds = 20
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

Add-Type -AssemblyName System.Windows.Forms
Add-Type -Namespace DoviSwitch -Name Windows -MemberDefinition @'
    private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    /// Top-level window of a process; packaged UWP apps render in a child of an ApplicationFrameHost frame.
    public static IntPtr FindMainWindow(int processId)
    {
        var found = IntPtr.Zero;
        EnumWindows((window, parameter) =>
        {
            if (IsWindowVisible(window) && (IsOwnedBy(window, processId) || HasChildOwnedBy(window, processId)))
                found = window;
            return found == IntPtr.Zero;
        }, IntPtr.Zero);
        return found;
    }

    public static void MoveTo(IntPtr window, int x, int y)
    {
        const int Restore = 9;
        const uint NoSizeNoZOrder = 0x0001 | 0x0004;
        ShowWindow(window, Restore);
        SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, NoSizeNoZOrder);
    }

    private static bool HasChildOwnedBy(IntPtr window, int processId)
    {
        var owned = false;
        EnumChildWindows(window, (child, parameter) => !(owned = IsOwnedBy(child, processId)), IntPtr.Zero);
        return owned;
    }

    private static bool IsOwnedBy(IntPtr window, int processId)
    {
        uint owner;
        GetWindowThreadProcessId(window, out owner);
        return owner == processId;
    }
'@

$results = [System.Collections.Generic.List[object]]::new()
$players = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()
$script:playerName = $null

function Get-DolbyVisionMonitor {
    # doctor lists the switched monitors as '  * <name> <flavor>'.
    foreach ($line in (& $Executable doctor)) {
        if ($line -match '^\s+\*\s+(?<name>.+?)\s+(?<flavor>Hdr10|DolbyVision)$') { return [pscustomobject]@{ Name = $Matches.name; Flavor = $Matches.flavor } }
    }
    throw "No Dolby Vision monitor switched by DoviSwitch reported by '$Executable doctor'."
}

function Wait-Flavor([string] $Flavor, [int] $TimeoutSeconds) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if ((Get-DolbyVisionMonitor).Flavor -eq $Flavor) { return [math]::Round($watch.Elapsed.TotalSeconds, 1) }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Test-FlavorHeld([string] $Flavor, [int] $Seconds) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        if ((Get-DolbyVisionMonitor).Flavor -ne $Flavor) { return $false }
        Start-Sleep -Milliseconds 250
    }
    return $true
}

function Add-Result([string] $Scenario, [string] $Result, [string] $Detail) {
    $results.Add([pscustomobject]@{ Scenario = $Scenario; Result = $Result; Detail = $Detail })
}

function Add-Check([string] $Scenario, [bool] $Passed, [string] $Detail) {
    Add-Result -Scenario $Scenario -Result $(if ($Passed) { 'PASS' } else { 'FAIL' }) -Detail $Detail
}

function Add-SwitchCheck([string] $Scenario, [string] $Flavor, $Elapsed) {
    $detail = if ($null -ne $Elapsed) { "$Flavor after $Elapsed s" } else { "still not $Flavor" }
    Add-Check -Scenario $Scenario -Passed ($null -ne $Elapsed) -Detail $detail
}

function Open-Clip([string] $Clip, [int] $ExpectedPlayers = 1) {
    $launched = Get-Date
    Open-WithRetry (Join-Path $PSScriptRoot "$Clip.mp4")
    $watch = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 500
        $started = @(Get-Process | Where-Object { try { $_.StartTime -ge $launched -and (Test-IsPlayer $_) } catch { $false } })
    } while ($started.Count -lt $ExpectedPlayers -and $watch.Elapsed.TotalSeconds -lt 15)

    foreach ($player in $started) { $players.Add($player) }
    return $started
}

function Open-WithRetry([string] $Path) {
    # Packaged players refuse activation (0x80040905) for a moment after their previous instance was killed.
    for ($attempt = 1; ; $attempt++) {
        try { Start-Process $Path; return }
        catch { if ($attempt -ge 10) { throw } }
        Start-Sleep -Seconds 1
    }
}

function Test-IsPlayer([System.Diagnostics.Process] $Process) {
    # The player is unknown until it loads DolbyVisionPlugin.dll; from then on, its name identifies it.
    if ($script:playerName) { return $Process.ProcessName -eq $script:playerName }
    return $Process.Modules.ModuleName -contains 'DolbyVisionPlugin.dll'
}

function Close-StartedPlayer {
    foreach ($player in $players) { Stop-Process -Id $player.Id -ErrorAction SilentlyContinue }
    foreach ($player in $players) { [void]$player.WaitForExit(5000) }
    $players.Clear()
}

function Test-DolbyVisionClipSwitchesAndRestoresOnClose {
    $started = @(Open-Clip 'dolby-vision')
    if ($started.Count -eq 0) { throw 'No player loaded DolbyVisionPlugin.dll: is the default .mp4 player a Media Foundation one?' }

    $script:playerName = $started[0].ProcessName
    Add-SwitchCheck -Scenario "Dolby Vision clip in $script:playerName switches the monitor" -Flavor 'DolbyVision' -Elapsed (Wait-Flavor 'DolbyVision' $SwitchTimeoutSeconds)
    Close-StartedPlayer
    Add-SwitchCheck -Scenario 'Closing the player restores HDR10 at once' -Flavor 'Hdr10' -Elapsed (Wait-Flavor 'Hdr10' $InstantRestoreSeconds)
}

function Test-Hdr10ClipKeepsHdr10 {
    [void](Open-Clip 'hdr10')
    Add-Check -Scenario 'HDR10 clip keeps HDR10' -Passed (Test-FlavorHeld 'Hdr10' $SwitchTimeoutSeconds) -Detail "watched $SwitchTimeoutSeconds s"
    Close-StartedPlayer
}

function Test-PlaybackMoveToAnotherMonitor {
    $scenario = 'Moving playback away and back'
    if ([Windows.Forms.Screen]::AllScreens.Count -lt 2) { Add-Result -Scenario $scenario -Result 'SKIP' -Detail 'single monitor'; return }

    $player = @(Open-Clip 'dolby-vision')[0]
    if ($null -eq (Wait-Flavor 'DolbyVision' $SwitchTimeoutSeconds)) { Add-Check -Scenario $scenario -Passed $false -Detail 'never switched'; return }

    $window = [DoviSwitch.Windows]::FindMainWindow($player.Id)
    $origin = [Windows.Forms.Screen]::FromHandle($window).WorkingArea
    $other = ([Windows.Forms.Screen]::AllScreens | Where-Object { $_.WorkingArea -ne $origin } | Select-Object -First 1).WorkingArea
    [DoviSwitch.Windows]::MoveTo($window, $other.X + 100, $other.Y + 100)
    Add-SwitchCheck -Scenario 'Moving playback to another monitor restores HDR10' -Flavor 'Hdr10' -Elapsed (Wait-Flavor 'Hdr10' $SwitchTimeoutSeconds)
    [DoviSwitch.Windows]::MoveTo($window, $origin.X + 100, $origin.Y + 100)
    Add-SwitchCheck -Scenario 'Moving playback back switches again' -Flavor 'DolbyVision' -Elapsed (Wait-Flavor 'DolbyVision' $SwitchTimeoutSeconds)
    Close-StartedPlayer
    [void](Wait-Flavor 'Hdr10' $SwitchTimeoutSeconds)
}

function Test-EndOfPlaybackRestoresAfterDebounce {
    $scenario = 'End of playback (player left open)'
    [void](Open-Clip 'dolby-vision')
    if ($null -eq (Wait-Flavor 'DolbyVision' $SwitchTimeoutSeconds)) { Add-Check -Scenario $scenario -Passed $false -Detail 'never switched'; Close-StartedPlayer; return }

    $elapsed = Wait-Flavor 'Hdr10' ($ClipSeconds + $DebounceSeconds + $SwitchTimeoutSeconds)
    if ($null -ne $elapsed) { Add-Result -Scenario $scenario -Result 'PASS' -Detail "HDR10 after $elapsed s"; Close-StartedPlayer; return }

    # Some players (Media Player) rebuild the pipeline at the end and hold a paused Dolby Vision frame, like a pause.
    Close-StartedPlayer
    $restored = Wait-Flavor 'Hdr10' $InstantRestoreSeconds
    $result = if ($null -ne $restored) { 'INFO' } else { 'FAIL' }
    Add-Result -Scenario $scenario -Result $result -Detail "$script:playerName holds a paused Dolby Vision frame; HDR10 on close after $restored s"
}

function Test-DolbyVisionHeldUntilLastPlayerClose {
    $scenario = 'Two players keep Dolby Vision until both close'
    $first = @(Open-Clip 'dolby-vision')[0]
    $second = @(Open-Clip 'dolby-vision' -ExpectedPlayers 1)
    if ($second.Count -eq 0) { Add-Result -Scenario $scenario -Result 'SKIP' -Detail "$script:playerName is single-instance"; Close-StartedPlayer; return }

    [void](Wait-Flavor 'DolbyVision' $SwitchTimeoutSeconds)
    Stop-Process -Id $first.Id
    $held = Test-FlavorHeld 'DolbyVision' ($DebounceSeconds + $InstantRestoreSeconds)
    Close-StartedPlayer
    $elapsed = Wait-Flavor 'Hdr10' ($InstantRestoreSeconds + $DebounceSeconds)
    Add-Check -Scenario $scenario -Passed ($held -and $null -ne $elapsed) -Detail "held after the first closed: $held, HDR10 after the last closed: $elapsed s"
}

$startedWatcher = $null
try {
    $monitor = Get-DolbyVisionMonitor
    if ($monitor.Flavor -ne 'Hdr10') { throw "$($monitor.Name) must start in HDR10 (run '$Executable dv off')." }
    if (-not (Get-CimInstance Win32_Process -Filter "Name='doviswitch.exe'" | Where-Object CommandLine -match '\swatch\b')) {
        $startedWatcher = Start-Process $Executable -ArgumentList 'watch' -WindowStyle Hidden -PassThru
        Start-Sleep -Seconds 2
    }

    Write-Information "Testing on $($monitor.Name): keep the player on this monitor." -InformationAction Continue
    Test-DolbyVisionClipSwitchesAndRestoresOnClose
    Test-Hdr10ClipKeepsHdr10
    Test-PlaybackMoveToAnotherMonitor
    Test-EndOfPlaybackRestoresAfterDebounce
    Test-DolbyVisionHeldUntilLastPlayerClose
}
finally {
    Close-StartedPlayer
    if ($startedWatcher) { Stop-Process -Id $startedWatcher.Id -ErrorAction SilentlyContinue }
    [void](& $Executable dv off)
    $results | Format-Table -AutoSize -Wrap
}

if ($results | Where-Object Result -eq 'FAIL') { exit 1 }
