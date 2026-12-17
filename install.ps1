# Installs (or updates) Easy Teleprompter from GitHub Releases for the current user.
# No admin rights needed. Works in Windows PowerShell 5.1 and PowerShell 7.
#
#   irm https://raw.githubusercontent.com/cicorias/teleprompter/main/install.ps1 | iex
#
# With options:
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/cicorias/teleprompter/main/install.ps1))) -Version v1.0.0.12
#   & ([scriptblock]::Create((irm https://raw.githubusercontent.com/cicorias/teleprompter/main/install.ps1))) -Uninstall
param(
    [string]$Version = 'latest',                                   # a release tag, e.g. v1.0.0.12
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Teleprompter'),
    [switch]$NoShortcut,
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # Invoke-WebRequest is far faster without the progress bar
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$repo = 'cicorias/teleprompter'
$programs = [Environment]::GetFolderPath('Programs')
$shortcut = Join-Path $programs 'Easy Teleprompter.lnk'
$oldShortcut = Join-Path $programs 'Teleprompter.lnk'   # name used by v1.0.0.3

function Remove-Install {
    Get-Process Teleprompter -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($InstallDir, [StringComparison]::OrdinalIgnoreCase) } |
        Stop-Process -Force
    if (Test-Path $InstallDir) {
        # Only delete a folder that holds a Teleprompter install, never an arbitrary directory.
        if (-not (Test-Path (Join-Path $InstallDir 'Teleprompter.exe')) -and (Get-ChildItem $InstallDir -Force | Select-Object -First 1)) {
            throw "$InstallDir isn't empty and doesn't contain Teleprompter.exe; not touching it."
        }
        Remove-Item -Recurse -Force $InstallDir
    }
}

if ($Uninstall) {
    Remove-Install
    foreach ($s in $shortcut, $oldShortcut) { if (Test-Path $s) { Remove-Item $s } }
    Write-Host "Easy Teleprompter removed. Your script and settings are still in $env:LOCALAPPDATA\Teleprompter (delete that folder to remove them)."
    return
}

$arch = try { [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() } catch { $env:PROCESSOR_ARCHITECTURE }
$arch = if ($arch -match 'Arm64') { 'arm64' } else { 'x64' }
$asset = "Teleprompter-win-$arch.zip"
$base = if ($Version -eq 'latest') { "https://github.com/$repo/releases/latest/download" } else { "https://github.com/$repo/releases/download/$Version" }

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("teleprompter-" + [guid]::NewGuid())
New-Item -ItemType Directory $tmp | Out-Null
try {
    Write-Host "Downloading $asset ($Version)..."
    $zip = Join-Path $tmp $asset
    Invoke-WebRequest "$base/$asset" -OutFile $zip -UseBasicParsing
    Invoke-WebRequest "$base/SHA256SUMS" -OutFile (Join-Path $tmp 'SHA256SUMS') -UseBasicParsing

    $expected = (Get-Content (Join-Path $tmp 'SHA256SUMS') | Where-Object { $_ -match "\s\*?$([regex]::Escape($asset))$" }) -replace '\s.*$', ''
    $actual = (Get-FileHash $zip -Algorithm SHA256).Hash
    if (-not $expected -or $expected -ne $actual) { throw "Checksum mismatch for $asset (expected '$expected', got '$actual')." }

    Remove-Install
    New-Item -ItemType Directory -Force $InstallDir | Out-Null
    Expand-Archive $zip -DestinationPath $InstallDir -Force
} finally {
    Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
}

$exe = Join-Path $InstallDir 'Teleprompter.exe'
if (Test-Path $oldShortcut) { Remove-Item $oldShortcut }
if (-not $NoShortcut) {
    $lnk = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
    $lnk.TargetPath = $exe
    $lnk.WorkingDirectory = $InstallDir
    $lnk.Description = 'Teleprompter overlay for presenting'
    $lnk.Save()
}

$ver = (Get-Item $exe).VersionInfo.FileVersion
Write-Host "Easy Teleprompter $ver installed to $InstallDir" -ForegroundColor Green
if (-not $NoShortcut) { Write-Host 'Start it from the Start menu ("Easy Teleprompter") or run:' } else { Write-Host 'Run:' }
Write-Host "  & '$exe'"
