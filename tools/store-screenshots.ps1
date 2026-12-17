# Captures Store/README screenshots (1920x1080 PNG) of the real app window on a plain
# background. Uses a throwaway settings folder, so your own script and settings aren't touched.
# Quit Teleprompter first.
#
#   .\tools\store-screenshots.ps1
#
# Output: docs\store\*.png and docs\screenshot.png
param([string]$OutDir = (Join-Path $PSScriptRoot '..\docs\store'))
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
New-Item -ItemType Directory -Force $OutDir | Out-Null

Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ShotNative {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
}
'@
[ShotNative]::SetProcessDpiAwarenessContext([IntPtr]-4) | Out-Null  # per-monitor v2

if (Get-Process Teleprompter -ErrorAction SilentlyContinue) { throw 'Quit Teleprompter first.' }

Write-Host 'Building...'
dotnet build (Join-Path $root 'Teleprompter\Teleprompter.csproj') -c Release -p:Platform=x64 | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$exe = Get-ChildItem (Join-Path $root 'Teleprompter\bin\x64\Release') -Recurse -Filter Teleprompter.exe |
    Where-Object { $_.DirectoryName -notmatch 'win-x64|win-arm64' } | Select-Object -First 1

$script = @'
# Q3 Product Update

Thanks everyone for joining. I'll keep this to **fifteen minutes** and leave time for questions.

==[next slide]==

## Where we landed

- Shipped the new onboarding flow to *all* customers
- Cut median setup time from 12 minutes to **under 4**
- Support tickets about setup are down 38%

> The best feedback we got: "it just worked the first time."

==[pause]==

## What's next

Next quarter we're focused on three things: reliability, the mobile experience, and making reporting faster.

==[next slide]==

Let's start with reliability, because it's the one you asked about most...
'@

function Get-Shot([string]$name, [hashtable]$opts, [string[]]$keys) {
    $dir = Join-Path ([IO.Path]::GetTempPath()) ("teleprompter-shots-" + [guid]::NewGuid())
    New-Item -ItemType Directory $dir | Out-Null
    $settings = @{
        Markdown = $script; Speed = 40; FontSize = $opts.FontSize; Opacity = 100; HideFromCapture = $false
        X = 200; Y = 120; Width = $opts.Width; Height = $opts.Height
    }
    $settings | ConvertTo-Json | Set-Content (Join-Path $dir 'settings.json')

    $env:TELEPROMPTER_SETTINGS_DIR = $dir
    $p = Start-Process $exe.FullName -PassThru
    Remove-Item Env:\TELEPROMPTER_SETTINGS_DIR
    try {
        for ($i = 0; $i -lt 50 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 200; $p.Refresh() }
        $h = $p.MainWindowHandle
        Start-Sleep -Seconds 2
        # Ctrl+Alt (^%) keys are the app's global hotkeys and work without focus; others need it.
        foreach ($k in $keys) {
            [ShotNative]::SetForegroundWindow($h) | Out-Null
            Start-Sleep -Milliseconds 300
            [System.Windows.Forms.SendKeys]::SendWait($k)
            Start-Sleep -Milliseconds 1500
        }

        $r = New-Object ShotNative+RECT
        [ShotNative]::GetWindowRect($h, [ref]$r) | Out-Null
        $w = $r.Right - $r.Left; $hh = $r.Bottom - $r.Top
        $win = [System.Drawing.Bitmap]::new($w, $hh)
        $g = [System.Drawing.Graphics]::FromImage($win)
        $hdc = $g.GetHdc()
        [ShotNative]::PrintWindow($h, $hdc, 2) | Out-Null  # PW_RENDERFULLCONTENT
        $g.ReleaseHdc($hdc); $g.Dispose()
    } finally {
        $p.CloseMainWindow() | Out-Null
        if (-not $p.WaitForExit(3000)) { $p.Kill() }
        Remove-Item -Recurse -Force $dir
    }

    # Compose onto a 1920x1080 background.
    $W = 1920; $H = 1080
    $canvas = [System.Drawing.Bitmap]::new($W, $H)
    $g = [System.Drawing.Graphics]::FromImage($canvas)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'
    $bg = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.Point]::new(0, 0), [System.Drawing.Point]::new($W, $H),
        [System.Drawing.Color]::FromArgb(255, 44, 62, 94), [System.Drawing.Color]::FromArgb(255, 20, 24, 34))
    $g.FillRectangle($bg, 0, 0, $W, $H)

    $scale = [Math]::Min(1.0, [Math]::Min(($W - 160) / $w, ($H - 200) / $hh))
    $dw = [int]($w * $scale); $dh = [int]($hh * $scale)
    $x = [int](($W - $dw) / 2); $y = [int](($H - $dh) / 2) + 40
    $shadow = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(90, 0, 0, 0))
    $g.FillRectangle($shadow, $x + 10, $y + 14, $dw, $dh)
    $g.DrawImage($win, $x, $y, $dw, $dh)

    $font = [System.Drawing.Font]::new('Segoe UI Semibold', 30)
    $fmt = [System.Drawing.StringFormat]::new(); $fmt.Alignment = 'Center'
    $g.DrawString($opts.Caption, $font, [System.Drawing.Brushes]::White, [System.Drawing.RectangleF]::new(0, 50, $W, 60), $fmt)
    $g.Dispose()

    $path = Join-Path $OutDir $name
    $canvas.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $canvas.Dispose(); $win.Dispose()
    Write-Host "  $path"
    return $path
}

Write-Host 'Capturing...'
$first = Get-Shot '1-presenting.png' @{ FontSize = 40; Width = 1500; Height = 720; Caption = 'Read your script while you look at the camera' } @()
Get-Shot '2-cues.png' @{ FontSize = 48; Width = 1500; Height = 720; Caption = 'Highlight cues like [pause] and [next slide]' } @('^%{PGDN}', '^%{PGDN}', '^%{PGDN}') | Out-Null
Get-Shot '3-edit.png' @{ FontSize = 40; Width = 1500; Height = 720; Caption = 'Paste your script as Markdown' } @('{F5}') | Out-Null
Copy-Item $first (Join-Path $root 'docs\screenshot.png') -Force
Write-Host 'Done.'
