<#
.SYNOPSIS
  Builds the Microsoft Store package: artifacts/store/LightVideoDownloader-<version>-x64.msix.
  Runs the tests, publishes self-contained (win-x64-store), fetches the download tools into the package
  (yt-dlp, the LGPL build of FFmpeg, Deno), stages the logos and the filled-in manifest, indexes the logos
  (resources.pri) and packs with makeappx.

  The Store build ships its tools inside the package because Store policy 10.2.2 forbids downloading executable
  code after install; the app detects it is packaged and turns off its own tool download and yt-dlp self-update.
  Partner Center signs the upload, so the .msix is unsigned and won't install by double-click (App Installer says
  0x800B010A). That's expected: test with -Install instead.

.PARAMETER Install
  Also install the staged folder for testing (Add-AppxPackage -Register). Needs Developer Mode, no certificate.
  Uninstall with: Get-AppxPackage *LightVideoDownloader* | Remove-AppxPackage

.PARAMETER SkipTests
  Don't run dotnet test first.

.PARAMETER RefreshTools
  Download the tools again instead of reusing artifacts/tools-cache (do this before each Store release so the
  package carries the newest yt-dlp).

.NOTES
  Identity: build/store/identity.json holds the values from Partner Center → Product management → Product identity
  ({ "IdentityName", "Publisher": "CN=...", "PublisherDisplayName", "DisplayName": <the reserved name, exactly>,
  "PackageFamilyName", "StoreId" }). Without it a development identity is used: fine for -Install, but Partner
  Center rejects that package.

.EXAMPLE
  ./build/build-msix.ps1 -Install
#>
param([switch]$Install, [switch]$SkipTests, [switch]$RefreshTools)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue' # Invoke-WebRequest is many times slower with the progress bar
$root = Split-Path $PSScriptRoot -Parent
$storeDir = Join-Path $PSScriptRoot 'store'
$project = Join-Path $root 'src/LightVideoDownloader/LightVideoDownloader.csproj'
$publishDir = Join-Path $root 'artifacts/store-publish'
$stageDir = Join-Path $root 'artifacts/msix-stage'
$toolsCache = Join-Path $root 'artifacts/tools-cache'
$outputDir = Join-Path $root 'artifacts/store'

# Windows SDK tools: the newest installed version that has makeappx.
$sdkBin = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1 | ForEach-Object DirectoryName
if (-not $sdkBin) { throw 'Windows SDK not found (makeappx.exe). Install the Windows 10/11 SDK.' }
$makeappx = Join-Path $sdkBin 'makeappx.exe'
$makepri = Join-Path $sdkBin 'makepri.exe'

# Version: <Version> from the csproj plus ".0", because the Store reserves the 4th part.
$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "No <Version> in $project" }
$packageVersion = "$version.0"

$identityFile = Join-Path $storeDir 'identity.json'
if (Test-Path $identityFile) {
    $identity = Get-Content $identityFile -Raw | ConvertFrom-Json
} else {
    Write-Warning 'build/store/identity.json not found: using a development identity. Partner Center will reject this package.'
    $identity = [pscustomobject]@{
        IdentityName = 'LightVideoDownloader.Dev'
        Publisher = 'CN=LightVideoDownloader Dev'
        PublisherDisplayName = 'Light Video Downloader (development)'
        DisplayName = 'Light Video Downloader'
    }
}
foreach ($field in 'IdentityName', 'Publisher', 'PublisherDisplayName', 'DisplayName') {
    if (-not $identity.$field) { throw "build/store/identity.json has no $field" }
}

# Windows derives the package family name from Name + a hash of Publisher: the first 8 bytes of SHA-256 over the
# UTF-16LE publisher, written as 13 Crockford base-32 characters. Matching the PFN Partner Center shows catches
# a mistyped Publisher before the upload does.
function Get-PackageFamilyName([string]$name, [string]$publisher) {
    $hash = [System.Security.Cryptography.SHA256]::HashData([System.Text.Encoding]::Unicode.GetBytes($publisher))
    $bits = -join ($hash[0..7] | ForEach-Object { [Convert]::ToString($_, 2).PadLeft(8, '0') }) + '0'
    $alphabet = '0123456789abcdefghjkmnpqrstvwxyz'
    $id = -join (0..12 | ForEach-Object { $alphabet[[Convert]::ToInt32($bits.Substring($_ * 5, 5), 2)] })
    "${name}_$id"
}
$familyName = Get-PackageFamilyName $identity.IdentityName $identity.Publisher
if ($identity.PackageFamilyName -and $identity.PackageFamilyName -ne $familyName) {
    throw "build/store/identity.json: Name and Publisher give $familyName, but Partner Center says $($identity.PackageFamilyName). Recheck Publisher."
}

if (-not $SkipTests) {
    Write-Host 'Running tests...'
    dotnet test (Join-Path $root 'tests/LightVideoDownloader.Tests') --nologo
    if ($LASTEXITCODE) { throw 'Tests failed' }
}

# --- Download tools (cached) -----------------------------------------------------------------------------------
# LGPL FFmpeg: the app only merges/remuxes video and encodes audio (MP3 via LAME, AAC, Opus, FLAC, WAV), all of
# which the LGPL build has; it avoids the GPL obligations that shipping the GPL build would bring.
$tools = @(
    @{ Name = 'yt-dlp';  Url = 'https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe'; File = 'yt-dlp.exe' },
    # Stable FFmpeg release branch (not nightly master); bump the branch when a new FFmpeg release is out.
    @{ Name = 'FFmpeg';  Url = 'https://github.com/BtbN/FFmpeg-Builds/releases/latest/download/ffmpeg-n9.1-latest-win64-lgpl-9.1.zip'; File = 'ffmpeg-lgpl.zip' },
    @{ Name = 'Deno';    Url = 'https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip'; File = 'deno.zip' }
)
if ($RefreshTools -and (Test-Path $toolsCache)) { Remove-Item $toolsCache -Recurse -Force }
New-Item -ItemType Directory -Force $toolsCache | Out-Null
foreach ($t in $tools) {
    $target = Join-Path $toolsCache $t.File
    if (-not (Test-Path $target)) {
        Write-Host "Downloading $($t.Name)..."
        Invoke-WebRequest $t.Url -OutFile "$target.part" -UseBasicParsing
        Move-Item "$target.part" $target -Force
    }
}
# yt-dlp.exe bundles Python and libraries; their licences are in the repo at the same tag as the binary.
$ytdlpLicenses = Join-Path $toolsCache 'yt-dlp-THIRD_PARTY_LICENSES.txt'
if (-not (Test-Path $ytdlpLicenses)) {
    $tag = (& (Join-Path $toolsCache 'yt-dlp.exe') --version).Trim()
    Write-Host "Downloading yt-dlp $tag third-party licences..."
    Invoke-WebRequest "https://raw.githubusercontent.com/yt-dlp/yt-dlp/$tag/THIRD_PARTY_LICENSES.txt" -OutFile $ytdlpLicenses -UseBasicParsing
}

Write-Host "Publishing $version (self-contained, not single-file)..."
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish $project -p:PublishProfile=win-x64-store
if ($LASTEXITCODE) { throw 'dotnet publish failed' }

Write-Host 'Staging...'
if ($Install) {
    # A registered loose install runs from the stage folder: remove it first, or the files are in use.
    Get-AppxPackage -Name $identity.IdentityName | Remove-AppxPackage
}
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
Copy-Item $publishDir $stageDir -Recurse
Copy-Item (Join-Path $root 'LICENSE') $stageDir
Copy-Item (Join-Path $storeDir 'Assets') (Join-Path $stageDir 'Assets') -Recurse

# Tools go next to the exe in tools\ (AppPaths.BundledToolsDir).
$stageTools = Join-Path $stageDir 'tools'
New-Item -ItemType Directory -Force $stageTools | Out-Null
Copy-Item (Join-Path $toolsCache 'yt-dlp.exe') $stageTools
$unzip = Join-Path $root 'artifacts/tools-unzip'
if (Test-Path $unzip) { Remove-Item $unzip -Recurse -Force }
Expand-Archive (Join-Path $toolsCache 'ffmpeg-lgpl.zip') (Join-Path $unzip 'ffmpeg')
Expand-Archive (Join-Path $toolsCache 'deno.zip') (Join-Path $unzip 'deno')
foreach ($exe in 'ffmpeg.exe', 'ffprobe.exe') {
    Get-ChildItem $unzip -Recurse -Filter $exe | Select-Object -First 1 | Copy-Item -Destination $stageTools
}
Get-ChildItem $unzip -Recurse -Filter 'deno.exe' | Select-Object -First 1 | Copy-Item -Destination $stageTools
foreach ($exe in 'yt-dlp.exe', 'ffmpeg.exe', 'ffprobe.exe', 'deno.exe') {
    if (-not (Test-Path (Join-Path $stageTools $exe))) { throw "tools\$exe missing from the stage" }
}

# The LGPL build must not contain GPL-only components; it must still encode MP3 (libmp3lame).
$ffmpegVersion = (& (Join-Path $stageTools 'ffmpeg.exe') -hide_banner -version | Select-Object -First 1)
$ffmpegConfig = (& (Join-Path $stageTools 'ffmpeg.exe') -hide_banner -version | Select-String 'configuration:').Line
if ($ffmpegConfig -match '--enable-gpl') { throw 'The bundled FFmpeg is a GPL build; use the LGPL build.' }
if ($ffmpegConfig -notmatch 'libmp3lame') { throw 'The bundled FFmpeg cannot encode MP3 (no libmp3lame).' }
$ytdlpVersion = (& (Join-Path $stageTools 'yt-dlp.exe') --version).Trim()
$denoVersion = ((& (Join-Path $stageTools 'deno.exe') --version) | Select-Object -First 1).Trim()

# Third-party notices: licences for everything in tools\, and where FFmpeg's source is (LGPL section 6).
$ffmpegLicense = Get-ChildItem (Join-Path $unzip 'ffmpeg') -Recurse -Filter 'LICENSE*' | Select-Object -First 1
$ffmpegCommit = if ($ffmpegVersion -match '-g([0-9a-f]{7,})') { $Matches[1] } else { $null }
$notices = @"
Light Video Downloader bundles the following programs, unmodified, in the tools folder.
Each is a separate program with its own licence.

yt-dlp $ytdlpVersion
  https://github.com/yt-dlp/yt-dlp  (The Unlicense)
  Licences of the components bundled in yt-dlp.exe: yt-dlp-THIRD_PARTY_LICENSES.txt

$ffmpegVersion
  LGPL build from https://github.com/BtbN/FFmpeg-Builds (licence text: FFmpeg-LICENSE.txt)
  FFmpeg is licensed under the GNU Lesser General Public License version 2.1 or later.
  Corresponding source: https://github.com/FFmpeg/FFmpeg$(if ($ffmpegCommit) { "/commit/$ffmpegCommit" })
  Build scripts and the source of the bundled libraries: https://github.com/BtbN/FFmpeg-Builds

$denoVersion
  https://github.com/denoland/deno  (MIT License, https://github.com/denoland/deno/blob/main/LICENSE.md)
"@
Set-Content (Join-Path $stageTools 'THIRD-PARTY-NOTICES.txt') $notices -Encoding utf8NoBOM
Copy-Item (Join-Path $toolsCache 'yt-dlp-THIRD_PARTY_LICENSES.txt') $stageTools
if ($ffmpegLicense) { Copy-Item $ffmpegLicense.FullName (Join-Path $stageTools 'FFmpeg-LICENSE.txt') }
Remove-Item $unzip -Recurse -Force
Write-Host "Bundled: yt-dlp $ytdlpVersion | $ffmpegVersion | $denoVersion"

$escape = { param($s) [System.Security.SecurityElement]::Escape($s) }
(Get-Content (Join-Path $storeDir 'AppxManifest.xml') -Raw).
    Replace('$(IdentityName)', (& $escape $identity.IdentityName)).
    Replace('$(Publisher)', (& $escape $identity.Publisher)).
    Replace('$(PublisherDisplayName)', (& $escape $identity.PublisherDisplayName)).
    Replace('$(DisplayName)', (& $escape $identity.DisplayName)).
    Replace('$(Version)', $packageVersion) |
    Set-Content (Join-Path $stageDir 'AppxManifest.xml') -Encoding utf8NoBOM

Write-Host 'Indexing logos (resources.pri)...'
# The scale-/targetsize- logo names only work through resources.pri; without it Windows can't find "Assets\StoreLogo.png".
$priConfig = Join-Path $root 'artifacts/priconfig.xml'
& $makepri createconfig /cf $priConfig /dq en-US /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE) { throw 'makepri createconfig failed' }
& $makepri new /pr $stageDir /cf $priConfig /mn (Join-Path $stageDir 'AppxManifest.xml') /of (Join-Path $stageDir 'resources.pri') /o | Out-Null
if ($LASTEXITCODE) { throw 'makepri new failed' }

Write-Host 'Packing...'
New-Item -ItemType Directory -Force $outputDir | Out-Null
$msix = Join-Path $outputDir "LightVideoDownloader-$version-x64.msix"
& $makeappx pack /d $stageDir /p $msix /o | Out-Null
if ($LASTEXITCODE) { throw 'makeappx pack failed' }
"wrote $msix ($([Math]::Round((Get-Item $msix).Length / 1MB, 1)) MB, version $packageVersion)"
'This .msix is unsigned, for upload to Partner Center (which signs it). To try it on this PC, use -Install.'

if ($Install) {
    Write-Host 'Installing the staged folder for testing...'
    Add-AppxPackage -Register (Join-Path $stageDir 'AppxManifest.xml')
    "installed: find $($identity.DisplayName) in Start. Remove with: Get-AppxPackage *$($identity.IdentityName)* | Remove-AppxPackage"
}
