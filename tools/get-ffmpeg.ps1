# Downloads the pinned ffmpeg build Cove uses into tools/ffmpeg/ (team decision, F-09).
# Run it once after cloning, and again whenever the pinned version below changes:
#   powershell -ExecutionPolicy Bypass -File tools/get-ffmpeg.ps1
# tools/ffmpeg/ is git-ignored: the build is about 200 MB, so it's never committed.

[CmdletBinding()]
param(
    # Download again even if this version is already there.
    [switch]$Force
)

$ErrorActionPreference = 'Stop'

# The pinned build: BtbN/FFmpeg-Builds, GPL, 64-bit Windows, static, release branch 8.1. GPL, not LGPL,
# because only the GPL build has libx264, which MP4 output and two-pass Compress need (team decision, F-09).
# A month-end build, which BtbN keeps for two years (their README's release retention policy);
# daily builds are deleted after 14 days. The hash is the one BtbN publishes in checksums.sha256.
$Version = 'n8.1.3-1018-g945159fc5b'
$Url = 'https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/download/autobuild-2026-11-30-12-45/ffmpeg-n8.1.3-1018-g945159fc5b-win64-gpl-8.1.zip'
$Sha256 = '69f58130894c67902d03a475cc3faec8ed621118f803b32a954d430035762264'

$target = Join-Path $PSScriptRoot 'ffmpeg'
$versionFile = Join-Path $target 'VERSION.txt'

if (-not $Force -and (Test-Path (Join-Path $target 'ffmpeg.exe')) -and (Test-Path $versionFile) -and
    ((Get-Content $versionFile -Raw).Trim() -eq $Version)) {
    Write-Host "ffmpeg $Version is already in $target. Use -Force to download it again."
    exit 0
}

# A fresh folder of our own under %TEMP%, removed at the end whatever happens.
$work = Join-Path ([System.IO.Path]::GetTempPath()) ('cove-ffmpeg-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $zip = Join-Path $work 'ffmpeg.zip'

    # Windows PowerShell 5.1 may default to old TLS versions, which GitHub refuses.
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    Write-Host "Downloading ffmpeg $Version (about 200 MB)..."
    # The progress bar makes Invoke-WebRequest many times slower in Windows PowerShell.
    $oldProgress = $ProgressPreference
    $ProgressPreference = 'SilentlyContinue'
    try {
        Invoke-WebRequest -Uri $Url -OutFile $zip -UseBasicParsing
    }
    finally {
        $ProgressPreference = $oldProgress
    }

    $actual = (Get-FileHash -Path $zip -Algorithm SHA256).Hash
    if ($actual -ne $Sha256) {
        throw "The download doesn't match the pinned hash, so it wasn't used.`n  expected $Sha256`n  got      $actual"
    }
    Write-Host 'Hash checked.'

    $unzipped = Join-Path $work 'unzipped'
    Expand-Archive -Path $zip -DestinationPath $unzipped

    # The zip holds one top-level folder with bin\ inside; find the files rather than assume its name.
    $files = @('ffmpeg.exe', 'ffprobe.exe') | ForEach-Object {
        $name = $_
        $found = Get-ChildItem -Path $unzipped -Recurse -File -Filter $name | Select-Object -First 1
        if ($null -eq $found) {
            throw "$name wasn't in the download."
        }
        $found
    }
    $license = Get-ChildItem -Path $unzipped -Recurse -File -Filter 'LICENSE.txt' | Select-Object -First 1

    New-Item -ItemType Directory -Force -Path $target | Out-Null
    foreach ($file in $files) {
        Copy-Item -Path $file.FullName -Destination $target -Force
    }
    if ($null -ne $license) {
        # GPL: the license travels with the binaries (the installer copies this folder as is).
        Copy-Item -Path $license.FullName -Destination (Join-Path $target 'LICENSE.txt') -Force
    }
    Set-Content -Path $versionFile -Value $Version -Encoding ASCII

    Write-Host "ffmpeg $Version is ready in $target"
}
finally {
    Remove-Item -Path $work -Recurse -Force -ErrorAction SilentlyContinue
}
