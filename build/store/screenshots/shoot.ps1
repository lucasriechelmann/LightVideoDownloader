<#
.SYNOPSIS
  Helpers for the Microsoft Store screenshots. Dot-source, then drive the app step by step:
    . build/store/screenshots/shoot.ps1
    Start-Demo                 # fresh demo data folder, starts the Debug exe on it at 1920x1080
    Save-Shot 1-analyze        # capture into build/store/screenshots/<name>.png
    Stop-Demo
  The Debug build reads LVD_DATA_DIR, so the real settings are never opened or changed. The demo data folder lives
  under artifacts/ (git-ignored, outside the user profile, because Settings shows the tools path) and gets the
  tools copied from the MSIX stage, so nothing is downloaded. Build Debug and run build/build-msix.ps1 first.
  Use Creative Commons content only (Blender's open movies), and only Analyze: nothing needs to be downloaded.
#>
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class ShotNative {
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
  public struct RECT { public int L, T, R, B; }
}
'@
[void][ShotNative]::SetThreadDpiAwarenessContext([IntPtr]-4)   # per-monitor v2: sizes in physical pixels

$script:Root = Split-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -Parent
$script:Out = $PSScriptRoot
$script:Exe = Join-Path $script:Root 'src\LightVideoDownloader\bin\Debug\net10.0\LightVideoDownloader.exe'

function Start-Demo([int]$Width = 1920, [int]$Height = 1080, [string]$Theme = 'Dark', [string]$Folder = 'D:\Videos') {
    $data = Join-Path $script:Root 'artifacts\demo-data'
    if (Test-Path $data) { Remove-Item $data -Recurse -Force }
    New-Item -ItemType Directory -Force (Join-Path $data 'tools') | Out-Null
    Copy-Item (Join-Path $script:Root 'artifacts\msix-stage\tools\*.exe') (Join-Path $data 'tools')
    @{ DownloadFolder = $Folder; Kind = 'Video'; Container = 'Mp4'; Quality = 'P1080'; AudioFormat = 'Mp3';
       Bitrate = 'K320'; MaxConcurrent = 2; Theme = $Theme } | ConvertTo-Json | Set-Content (Join-Path $data 'settings.json')
    $env:LVD_DATA_DIR = $data
    $p = Start-Process $script:Exe -PassThru
    for ($i = 0; $i -lt 40 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 250; $p.Refresh() }
    Start-Sleep 2
    [void][ShotNative]::ShowWindow($p.MainWindowHandle, 9)
    [void][ShotNative]::SetWindowPos($p.MainWindowHandle, [IntPtr]::Zero, 0, 0, $Width, $Height, 0x0040)
    # GetWindowRect includes the invisible resize border; grow the window so the visible frame is exactly the size.
    Start-Sleep -Milliseconds 300
    $w = Get-Rect $p.MainWindowHandle $false; $f = Get-Rect $p.MainWindowHandle $true
    $dx = ($w.R - $w.L) - ($f.R - $f.L); $dy = ($w.B - $w.T) - ($f.B - $f.T)
    [void][ShotNative]::SetWindowPos($p.MainWindowHandle, [IntPtr]::Zero, $w.L - $f.L, $w.T - $f.T, $Width + $dx, $Height + $dy, 0x0040)
    [void][ShotNative]::SetForegroundWindow($p.MainWindowHandle)
    Start-Sleep 1
    "started pid $($p.Id) on $data"
}

function Get-Rect([IntPtr]$h, [bool]$Frame) {
    $r = New-Object ShotNative+RECT
    if ($Frame) { [void][ShotNative]::DwmGetWindowAttribute($h, 9, [ref]$r, 16) } else { [void][ShotNative]::GetWindowRect($h, [ref]$r) }
    $r
}

# Each shell call is a new process: re-find the running Debug app.
function Get-Demo {
    $p = Get-Process LightVideoDownloader -ErrorAction SilentlyContinue | Where-Object Path -eq $script:Exe | Select-Object -First 1
    if (-not $p) { throw 'The Debug app is not running: call Start-Demo' }
    $p
}

# PrintWindow renders the whole window (Mica included) without the accent-colour border, then the invisible resize
# margins are cropped away so the image is the visible frame only. -Screen copies the screen instead: needed for open
# drop-downs (separate windows); the app must then be in front with nothing on top.
function Save-Shot([string]$Name, [switch]$Screen) {
    $h = (Get-Demo).MainWindowHandle
    $w = Get-Rect $h $false; $f = Get-Rect $h $true
    $bmp = New-Object System.Drawing.Bitmap ($f.R - $f.L), ($f.B - $f.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    if ($Screen) {
        [void][ShotNative]::SetForegroundWindow($h); Start-Sleep -Milliseconds 400
        $g.CopyFromScreen($f.L, $f.T, 0, 0, $bmp.Size)
    } else {
        $full = New-Object System.Drawing.Bitmap ($w.R - $w.L), ($w.B - $w.T)
        $fg = [System.Drawing.Graphics]::FromImage($full)
        $dc = $fg.GetHdc(); [void][ShotNative]::PrintWindow($h, $dc, 2); $fg.ReleaseHdc($dc); $fg.Dispose()
        $g.DrawImage($full, 0, 0, (New-Object System.Drawing.Rectangle ($f.L - $w.L), ($f.T - $w.T), $bmp.Width, $bmp.Height), [System.Drawing.GraphicsUnit]::Pixel)
        $full.Dispose()
    }
    $g.Dispose()
    $path = Join-Path $script:Out "$Name.png"
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    "$path $($f.R - $f.L)x$($f.B - $f.T)"
}

function Stop-Demo { $p = Get-Demo; [void]$p.CloseMainWindow(); Start-Sleep 2 }
