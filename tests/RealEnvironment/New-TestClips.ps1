<#
.SYNOPSIS
    Regenerates the synthetic Dolby Vision and HDR10 test clips used by Test-RealEnvironment.ps1, next to this script.

.DESCRIPTION
    Encodes SMPTE colour bars as HEVC Main10 PQ (HDR10), injects a generated Dolby Vision profile 8.1 RPU and muxes it
    with the 'dvh1' sample entry, the signalling Media Foundation needs to load DolbyVisionPlugin.dll. The HDR10 clip is
    the same picture without the RPU. No copyrighted content is involved.

    Requires ffmpeg (with libx265) and GPAC MP4Box on PATH:  winget install Gyan.FFmpeg GPAC.GPAC
    dovi_tool (MIT) is downloaded from its GitHub release and checked against a pinned SHA-256.

.EXAMPLE
    ./tests/RealEnvironment/New-TestClips.ps1
#>
[CmdletBinding()]
param(
    [ValidateRange(10, 120)]
    [int] $Seconds = 20
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$FrameRate = 24
$DoviToolVersion = '2.3.4'
$DoviToolSha256 = '0d9733d311dfe49f9dca0c350f7e6d978182673d333c6f07f7365daf9e6c81eb'
$Hdr10Parameters = 'log-level=error:keyint=48:hdr10=1:hdr10-opt=1:repeat-headers=1:colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc:' +
    'master-display=G(13250,34500)B(7500,3000)R(34000,16000)WP(15635,16450)L(10000000,1):max-cll=1000,400'

function Invoke-Tool([string] $Path, [string[]] $Arguments) {
    & $Path @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Path failed with exit code $LASTEXITCODE." }
}

function Get-DoviTool([string] $WorkDirectory) {
    $archive = Join-Path $WorkDirectory 'dovi_tool.zip'
    $uri = "https://github.com/quietvoid/dovi_tool/releases/download/$DoviToolVersion/dovi_tool-$DoviToolVersion-x86_64-pc-windows-msvc.zip"
    Invoke-WebRequest -Uri $uri -OutFile $archive -UseBasicParsing
    if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $DoviToolSha256) { throw 'dovi_tool archive hash mismatch.' }
    Expand-Archive $archive -DestinationPath $WorkDirectory -Force
    return Join-Path $WorkDirectory 'dovi_tool.exe'
}

foreach ($tool in 'ffmpeg', 'MP4Box') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool is not on PATH (winget install Gyan.FFmpeg GPAC.GPAC)." }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('doviswitch-clips-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $doviTool = Get-DoviTool $work
    $baseLayer = Join-Path $work 'hdr10.hevc'
    $dolbyVision = Join-Path $work 'dolby-vision.hevc'
    $rpu = Join-Path $work 'rpu.bin'
    $rpuConfig = Join-Path $work 'rpu.json'

    Invoke-Tool ffmpeg @('-hide_banner', '-loglevel', 'error', '-y',
        '-f', 'lavfi', '-i', "smptehdbars=size=1280x720:rate=$($FrameRate):duration=$Seconds",
        '-pix_fmt', 'yuv420p10le', '-c:v', 'libx265', '-crf', '30', '-x265-params', $Hdr10Parameters, '-f', 'hevc', $baseLayer)

    @{
        cm_version = 'V40'
        profile = '8.1'
        length = $Seconds * $FrameRate
        level6 = @{
            max_display_mastering_luminance = 1000
            min_display_mastering_luminance = 1
            max_content_light_level = 1000
            max_frame_average_light_level = 400
        }
    } | ConvertTo-Json | Set-Content $rpuConfig -Encoding Ascii
    Invoke-Tool $doviTool @('generate', '--json', $rpuConfig, '--rpu-out', $rpu)
    Invoke-Tool $doviTool @('inject-rpu', '--input', $baseLayer, '--rpu-in', $rpu, '--output', $dolbyVision)

    # 'f8.1' forces the dvh1 sample entry: players only take the Dolby Vision path for dvh1/dvhe.
    Invoke-Tool MP4Box @('-quiet', '-add', "$($dolbyVision):dvp=f8.1:fps=$FrameRate", '-brand', 'mp42isom', '-ab', 'dby1',
        '-new', (Join-Path $PSScriptRoot 'dolby-vision.mp4'))
    Invoke-Tool MP4Box @('-quiet', '-add', "$($baseLayer):fps=$FrameRate", '-new', (Join-Path $PSScriptRoot 'hdr10.mp4'))
}
finally {
    Remove-Item $work -Recurse -Force
}
