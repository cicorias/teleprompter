# Generates placeholder MSIX/Store logo assets for Teleprompter.
# Replace the PNGs in Teleprompter\Assets with designed artwork whenever you like (same names/sizes).
param([string]$OutDir = (Join-Path $PSScriptRoot '..\Teleprompter\Assets'))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $OutDir | Out-Null

function New-Logo([int]$w, [int]$h, [string]$name, [bool]$plate = $true) {
    $bmp = [System.Drawing.Bitmap]::new($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [Math]::Min($w, $h)              # glyph box size
    $ox = ($w - $s) / 2; $oy = ($h - $s) / 2
    if ($plate) {
        $r = $s * 0.18
        $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
        $path.AddArc($ox, $oy, $r * 2, $r * 2, 180, 90)
        $path.AddArc($ox + $s - $r * 2, $oy, $r * 2, $r * 2, 270, 90)
        $path.AddArc($ox + $s - $r * 2, $oy + $s - $r * 2, $r * 2, $r * 2, 0, 90)
        $path.AddArc($ox, $oy + $s - $r * 2, $r * 2, $r * 2, 90, 90)
        $path.CloseFigure()
        $g.FillPath([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 24, 24, 28)), $path)
    }

    # Text lines (the middle one is the "current" line next to the marker)
    $line = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(110, 242, 242, 242))
    $hot  = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 242, 242, 242))
    $accent = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 138, 180, 248))
    $lh = $s * 0.075; $left = $ox + $s * 0.34; $right = $ox + $s * 0.82
    $ys = @(0.26, 0.40, 0.54, 0.68)
    $widths = @(1.0, 0.85, 1.0, 0.6)
    for ($i = 0; $i -lt 4; $i++) {
        $brush = if ($i -eq 1) { $hot } else { $line }
        $g.FillRectangle($brush, [single]$left, [single]($oy + $s * $ys[$i]), [single](($right - $left) * $widths[$i]), [single]$lh)
    }
    # Reading-guide marker
    $my = $oy + $s * 0.40 + $lh / 2
    $pts = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new($ox + $s * 0.15, $my - $s * 0.09),
        [System.Drawing.PointF]::new($ox + $s * 0.27, $my),
        [System.Drawing.PointF]::new($ox + $s * 0.15, $my + $s * 0.09))
    $g.FillPolygon($accent, $pts)

    $g.Dispose()
    $bmp.Save((Join-Path $OutDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

# scale-200 assets referenced by Package.appxmanifest
New-Logo 88  88  'Square44x44Logo.scale-200.png'
New-Logo 24  24  'Square44x44Logo.targetsize-24_altform-unplated.png'
New-Logo 300 300 'Square150x150Logo.scale-200.png'
New-Logo 620 300 'Wide310x150Logo.scale-200.png'
New-Logo 100 100 'StoreLogo.scale-200.png'
New-Logo 1240 600 'SplashScreen.scale-200.png'

# Store listing logos (uploaded in Partner Center, not packaged)
$listing = Join-Path $PSScriptRoot '..\docs\store'
New-Item -ItemType Directory -Force $listing | Out-Null
$OutDir = $listing
New-Logo 300 300 'StoreLogo-300x300.png'
New-Logo 1080 1080 'StoreLogo-1080x1080.png'

Write-Host "Assets written."
